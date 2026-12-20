using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class GameMechanicActivationFailureTests
{
    [Fact]
    public void Repeated_Activation_Keeps_One_Instance_And_Successful_Suspension_Clears_It()
    {
        var activation = CreateActivation();
        var mechanic = new Mock<IGameMechanicLifecycle>();
        var factories = new Func<IGamePluginServices, IGameMechanicLifecycle>[] { _ => mechanic.Object };

        activation.Start(factories, Mock.Of<IGamePluginServices>());
        activation.Start(factories, Mock.Of<IGamePluginServices>());
        activation.Suspend();
        activation.Suspend();

        mechanic.Verify(value => value.Activate(), Times.Once);
        mechanic.Verify(value => value.Suspend(), Times.Once);
    }

    [Fact]
    public void Failed_Activation_Reports_The_Original_Error_And_The_Cleanup_Error()
    {
        var activation = CreateActivation();
        var mechanic = new Mock<IGameMechanicLifecycle>();
        var activationError = new InvalidOperationException("activation failed");
        var cleanupError = new IOException("cleanup failed");
        mechanic.Setup(value => value.Activate()).Throws(activationError);
        mechanic.Setup(value => value.Suspend()).Throws(cleanupError);

        var error = Assert.Throws<AggregateException>(() =>
            activation.Start([_ => mechanic.Object], Mock.Of<IGamePluginServices>()));

        Assert.Equal(new Exception[] { activationError, cleanupError }, error.InnerExceptions);
        activation.Suspend();
        mechanic.Verify(value => value.Suspend(), Times.Once);
    }

    [Fact]
    public void Failed_Suspension_Still_Stops_The_Other_Mechanics()
    {
        var activation = CreateActivation();
        var earlier = new Mock<IGameMechanicLifecycle>();
        var later = new Mock<IGameMechanicLifecycle>();
        var failure = new IOException("suspension failed");
        later.Setup(value => value.Suspend()).Throws(failure);
        activation.Start([_ => earlier.Object, _ => later.Object], Mock.Of<IGamePluginServices>());

        var error = Assert.Throws<AggregateException>(activation.Suspend);

        Assert.Same(failure, Assert.Single(error.InnerExceptions));
        earlier.Verify(value => value.Suspend(), Times.Once);
        activation.Suspend();
    }

    [Fact]
    public void Failed_replacement_reports_both_the_new_failure_and_failed_rollback()
    {
        var activation = CreateActivation();
        var original = new Mock<IGameMechanicLifecycle>();
        var rollback = new IOException("rollback");
        original.SetupSequence(m => m.Activate()).Pass().Throws(rollback);
        var services = Mock.Of<IGamePluginServices>();
        activation.Start([_ => original.Object], services);
        var failure = new InvalidOperationException("replacement");
        var scope = Mock.Of<IGameScope>();
        var errors = Assert.Throws<AggregateException>(() =>
            activation.Change(scope, scope, [_ => throw failure], services));
        Assert.Equal(new Exception[] { failure, rollback }, errors.InnerExceptions);
    }

    [Fact]
    public async Task Repeated_suspension_preserves_all_pending_cleanup()
    {
        var activation = CreateActivation();
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        foreach (var completion in new[] { first, second })
        {
            var mechanic = new Mock<IGameMechanicLifecycle>();
            mechanic.As<IGameSuspensionCleanup>().SetupGet(m => m.SuspensionCleanup).Returns(completion.Task);
            activation.Start([_ => mechanic.Object], Mock.Of<IGamePluginServices>());
            activation.Suspend();
        }
        second.SetResult();
        var pending = activation.Cleanup();
        Assert.False(pending.IsCompleted);
        first.SetResult();
        await pending.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private static Activation CreateActivation()
    {
        var target = ExtensionDependencyBranchTests.CreateLib("GameMechanicActivation", []);
        var type = target.GetType();
        var start = type.GetMethod("Activate")!
            .CreateDelegate<Action<IEnumerable<Func<IGamePluginServices, IGameMechanicLifecycle>>, IGamePluginServices>>(target);
        var suspend = type.GetMethod("Suspend")!.CreateDelegate<Action>(target);
        var change = type.GetMethod("Change")!.CreateDelegate<Action<IGameScope, IGameScope,
            IReadOnlyList<Func<IGamePluginServices, IGameMechanicLifecycle>>, IGamePluginServices>>(target);
        var cleanup = type.GetProperty("SuspensionCleanup")!.GetMethod!.CreateDelegate<Func<Task>>(target);
        return new(start, suspend, change, cleanup);
    }

    private sealed record Activation(
        Action<IEnumerable<Func<IGamePluginServices, IGameMechanicLifecycle>>, IGamePluginServices> Start,
        Action Suspend,
        Action<IGameScope, IGameScope, IReadOnlyList<Func<IGamePluginServices, IGameMechanicLifecycle>>, IGamePluginServices> Change,
        Func<Task> Cleanup);
}
