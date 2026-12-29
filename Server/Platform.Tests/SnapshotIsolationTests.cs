using Adapters.Execution;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    private sealed class PausedStore(IJournalStore inner) : IJournalStore
    {
        public bool Durable => inner.Durable;
        public TaskCompletionSource Waiting { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public T Transact<T>(Address address, Func<Journal?, (T Result, Journal? Save)> action)
        {
            Waiting.TrySetResult();
            if (!Release.Task.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException();
            return inner.Transact(address, action);
        }
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Restore_publishes_only_the_validated_copy(bool disk)
    {
        await using var source = Start(new MemoryStore());
        await Seed(source);
        var input = source.Export("operator");
        var expected = Wire.Hash(input);
        var gate = new PausedStore(disk ? new FileStore(_directory) : new MemoryStore());
        await using var restored = Start(gate);
        var task = Task.Run(() => restored.Restore("operator", input));
        try
        {
            await gate.Waiting.Task.WaitAsync(TimeSpan.FromSeconds(5));
            input.Version = 1000;
            input.Entries.Clear();
            input.Owner = Second;
        }
        finally { gate.Release.TrySetResult(); }
        await task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(expected, Wire.Hash(restored.Export("operator")));
    }
}
