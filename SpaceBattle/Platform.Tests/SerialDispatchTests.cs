using Adapters.Execution;
using Platform.Contracts;

namespace Platform.Tests;

public sealed class SerialDispatchTests
{
    [Fact]
    public async Task Refusal_closes_admission_and_a_late_dispatch_cannot_run_the_command()
    {
        await using var root = await new ProfileBuilder().Add(new ExecutionModule()).Build().StartAsync();
        ICommand? selected = null;
        var api = new SerialInstance<Func<Reply>, Reply>(root, "execution", "one", new QueueScheduler(), 1, command =>
        {
            selected = command;
            return false;
        });
        var context = new CallContext("execution", "one", Guid.NewGuid(), "tester");
        var calls = 0;
        Reply Work() => new(Guid.NewGuid(), ++calls);

        var refusal = Assert.Throws<InvalidOperationException>(() => { _ = api.Execute(context, Work); });
        Assert.Equal("Dispatch failed.", refusal.Message);
        Assert.IsAssignableFrom<ICommand>(selected).Execute();
        Assert.Equal(new Outcome<Reply>.Rejected(Failure.Overloaded), await api.Execute(context, Work));
        await api.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, calls);
    }
}
