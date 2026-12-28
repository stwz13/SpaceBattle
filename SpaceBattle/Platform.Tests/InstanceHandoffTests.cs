using Platform.Contracts;

namespace Platform.Tests;

public sealed class InstanceHandoffTests
{
    [Fact]
    public async Task Only_an_explicit_peer_response_settles_a_transfer()
    {
        var confirm = new CommitConfirmation(3, TimeSpan.Zero, () => new UncertainCommitException("unknown"));
        var replies = new Queue<bool?>([null, false]);
        Assert.False(await confirm.Resolve(() => Task.FromResult(replies.Dequeue())));
        Assert.True(await confirm.Resolve(() => Task.FromResult<bool?>(true)));
        var failed = 0;
        await Assert.ThrowsAsync<UncertainCommitException>(() => confirm.Resolve(() =>
        {
            failed++;
            throw new IOException();
        }));
        Assert.Equal(3, failed);
    }

    [Fact]
    public async Task A_request_id_reuses_the_same_result_but_never_a_different_address()
    {
        var calls = 0;
        var move = new TransferRequests((_, _) => ++calls == 1 ? Task.FromException(new IOException()) : Task.CompletedTask);
        var id = Guid.NewGuid();
        await Assert.ThrowsAsync<ArgumentException>(() => move.Execute("a", Guid.Empty, "b"));
        await Assert.ThrowsAsync<IOException>(() => move.Execute("a", id, "b"));
        var receipt = await move.Execute("a", id, "b");
        Assert.True(receipt.Committed);
        Assert.Same(receipt, await move.Execute("a", id, "b"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => move.Execute("other", id, "b"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => move.Execute("a", id, "other"));
        Assert.Equal(2, calls);
    }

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
