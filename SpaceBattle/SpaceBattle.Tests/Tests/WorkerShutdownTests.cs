using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class WorkerShutdownTests
{
    [Fact]
    public async Task Hard_Stop_Ends_An_Idle_Take_Without_Faulting()
    {
        var queue = new BlockingCommandQueue();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var inbox = new Mock<ICommandQueue>();
        inbox.Setup(x => x.Take()).Returns(() => { entered.TrySetResult(); return queue.Take(); });
        inbox.Setup(x => x.CompleteAdding()).Callback(queue.CompleteAdding);
        var worker = new ServerThread(inbox.Object, new BlockingCommandQueue(), new QueueScheduler(),
            new RecordingExceptionHandler(), new ExceptionFactory());
        var task = worker.Start();
        try { await entered.Task.WaitAsync(TimeSpan.FromSeconds(5)); }
        finally { worker.HardStop(); }
        await task.WaitAsync(TimeSpan.FromSeconds(5));
    }
}
