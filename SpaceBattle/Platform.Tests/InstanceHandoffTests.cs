using Platform.Contracts;

namespace Platform.Tests;

public sealed class InstanceHandoffTests
{
    private sealed class Arrival : IPreparedTransfer
    {
        public bool IsCommitted { get; set; }
        public void Abort() => throw new InvalidOperationException("An unknown outcome must remain fenced.");
    }

    private sealed class Counter : InstanceHandoff<string, object, int, Arrival>
    {
        public int Captures { get; private set; }
        public Arrival Prepared { get; } = new();
        private bool _lost;
        protected override string Find(string id) => id;
        protected override Task<int> Freeze(string source) => Task.FromResult(++Captures);
        protected override Task<Arrival> Prepare(object peer, int image) => Task.FromResult(Prepared);
        protected override void Publish(string source, Arrival arrival, object peer)
        {
            if (!_lost)
            {
                _lost = true;
                throw new UncertainCommitException("No acknowledgement.");
            }
            arrival.IsCommitted = true;
        }
        protected override Task Resume(string source) => throw new InvalidOperationException("Double ownership.");
        protected override Exception Conflict() => new InvalidOperationException("Wrong peer.");
    }

    [Fact]
    public async Task Unknown_outcome_reuses_original_preparation_and_forbids_another_owner()
    {
        var counter = new Counter();
        var peer = new object();
        await Assert.ThrowsAsync<UncertainCommitException>(() => counter.MoveAsync("one", peer));
        await Assert.ThrowsAsync<InvalidOperationException>(() => counter.MoveAsync("one", new object()));
        Assert.False(counter.Prepared.IsCommitted);
        await counter.MoveAsync("one", peer);
        Assert.Equal(1, counter.Captures);
        Assert.True(counter.Prepared.IsCommitted);
    }
}
