using App;
using Moq;
using SpaceBattle.Lib;
using System.Text.Json.Nodes;

namespace SpaceBattle.Tests;

public class ThreadRebalanceTests
{
    [Fact]
    public void A_Moved_Host_Without_A_Destination_Cannot_Accept_Messages()
    {
        var lifecycle = Mock.Of<IGameHostLifecycle>(host => host.State == MovedHostPhase.Instance);
        var transfer = new GameHostTransferService(lifecycle, new object(),
            () => throw new NotSupportedException(), _ => throw new NotSupportedException());
        var error = Assert.Throws<InvalidOperationException>(() => transfer.TrySend(Mock.Of<IMessage>()));
        Assert.Contains("destination", error.Message);
        Assert.Empty(transfer.Buffered);
    }

    internal static void Configure(RuntimeFixture fixture)
    {
        GameTransferTests.Configure(fixture);
        using var scope = fixture.Scope.Enter();
        new RegisterIoCDependencyRebalancing().Execute();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Relocated_Host_Uses_The_Target_Activation_Through_Its_Contract(bool withCleanup)
    {
        await using var fixture = new RuntimeFixture(2);
        Configure(fixture);
        var host = fixture.Runtime.Start("game");
        var target = fixture.Runtime.Server.Targets.Single(entry => entry.Thread != host.Thread).Thread;
        var payload = await host.BeginTransfer([], 10);
        var restored = fixture.Resolve<Func<string, IManagedGame>>(RuntimeServiceDependencies.Restore)(payload);
        restored.Paused = true;
        var destination = fixture.Resolve<Func<IManagedGame, ICommandTarget?, IManagedGameHost>>(
            RuntimeServiceDependencies.HostFactory)(restored, target);
        var activation = new Mock<IGameActivation>();
        var cleanupRead = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseCleanup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (withCleanup) activation.As<IGameSuspensionCleanup>().SetupGet(value => value.SuspensionCleanup).Returns(() =>
        {
            cleanupRead.SetResult();
            return releaseCleanup.Task;
        });
        activation.Setup(value => value.Activate()).Callback(() =>
            Assert.Equal(restored.Id, Ioc.Resolve<IGameWorld>(GameWorldDependencies.Context).Id));
        var substitute = new Mock<IManagedGameHost>(MockBehavior.Strict);
        substitute.SetupGet(value => value.Game).Returns(destination.Game);
        substitute.SetupGet(value => value.Thread).Returns(destination.Thread);
        substitute.SetupGet(value => value.Runner).Returns(destination.Runner);
        substitute.SetupGet(value => value.Activation).Returns(activation.Object);
        substitute.Setup(value => value.Activate(It.IsAny<IReadOnlyCollection<IMessage>>()))
            .Callback((IReadOnlyCollection<IMessage> messages) => destination.Activate(messages));
        host.Relocate(substitute.Object);
        Assert.Same(host, fixture.Runtime.Find("game"));
        Assert.Same(target, host.Thread);

        var snapshot = host.PauseAndSnapshot();
        var timeout = TimeSpan.FromSeconds(10);
        try
        {
            if (withCleanup)
            {
                await cleanupRead.Task.WaitAsync(timeout);
                Assert.False(snapshot.IsCompleted);
            }
        }
        finally { releaseCleanup.TrySetResult(); }
        await snapshot.WaitAsync(timeout);
        await host.Resume();
        activation.Verify(value => value.Suspend(), Times.Once);
        activation.Verify(value => value.Activate(), Times.Once);
    }

    [Fact]
    public async Task Snapshot_Of_A_Restored_Game_Before_Its_First_Turn_Preserves_Its_Items()
    {
        await using var fixture = new RuntimeFixture();
        const string payload = """
            {"gameId":"game","items":[{"id":"s1","kind":"Ship","properties":{"Fuel":{"type":"int","value":12}}}],"commands":[]}
            """;
        var restored = fixture.Resolve<Func<string, IManagedGame>>(RuntimeServiceDependencies.Restore)(payload);
        restored.Paused = true;
        var host = fixture.Resolve<Func<IManagedGame, ICommandTarget?, IManagedGameHost>>(
            RuntimeServiceDependencies.HostFactory)(restored, null);

        var snapshot = await host.PauseAndSnapshot().WaitAsync(TimeSpan.FromSeconds(10));

        var document = JsonNode.Parse(snapshot)!.AsObject();
        var item = Assert.Single(document["items"]!.AsArray());
        Assert.Equal(12, item!["properties"]!["Fuel"]!["value"]!.GetValue<int>());
        Assert.Empty(document["commands"]!.AsArray());
        await host.Resume().WaitAsync(TimeSpan.FromSeconds(10));
        await host.Enqueue(() => Assert.Single(Ioc.Resolve<IGameWorld>(GameWorldDependencies.Context).Storage.GetSnapshot()))
            .WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Empty(fixture.Errors.Handled);
    }

    [Fact]
    public async Task Thread_Removal_Rolls_Back_When_A_Moved_Game_Cannot_Activate()
    {
        var activationError = new InvalidOperationException("The relocated game could not activate.");
        IManagedGame? original = null;
        await using var fixture = new RuntimeFixture(activation: host =>
        {
            var activation = new Mock<IGameActivation>();
            activation.Setup(value => value.Activate()).Callback(() =>
            {
                if (!ReferenceEquals(host.Game, original)) throw activationError;
            });
            original ??= host.Game;
            return activation.Object;
        });
        Configure(fixture);
        using (fixture.Scope.Enter()) new RegisterIoCDependencyThreadRemoval().Execute();
        var source = fixture.Runtime.Start("game");
        var member = fixture.Runtime.Server.Targets.Single(entry => entry.Thread == source.Thread);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            fixture.Resolve<Task>("Server.RemoveThread", member.Id).WaitAsync(TimeSpan.FromSeconds(10)));

        Assert.Same(activationError, error);
        Assert.Same(source, fixture.Runtime.Find("game"));
        Assert.Same(member.Thread, source.Thread);
        Assert.Same(original, source.Game);
        Assert.Equal(RunningHostPhase.Instance, source.State);
        Assert.Contains(member, fixture.Runtime.Server.Targets);
        source.Send(RuntimeFixture.Message("game", 7));
        await source.Enqueue(() => { }).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(7, Assert.Single(fixture.Seen).Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rebalance_Uses_Asynchronous_Activation_Before_Changing_Placement(bool activationFails)
    {
        await using var fixture = new RuntimeFixture(2);
        GameTransferTests.Configure(fixture);
        var host = fixture.Runtime.Start("game");
        var origin = host.Thread;
        var member = fixture.Runtime.Server.Targets.Single(entry => entry.Thread == origin);
        var target = fixture.Runtime.Server.Targets.Single(entry => entry.Id != member.Id).Thread;
        var originalFactory = fixture.Resolve<Func<IManagedGame, ICommandTarget?, IManagedGameHost>>(
            RuntimeServiceDependencies.HostFactory);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var activationError = new InvalidOperationException("The asynchronous activation failed.");
        var replacement = new Mock<IManagedGameHost>();
        var overrides = fixture.Resolve<object>("IoC.Scope.Create");
        using (new GameScope(overrides).Enter())
        {
            RuntimeFixture.Register(RuntimeServiceDependencies.HostFactory, _ =>
                (Func<IManagedGame, ICommandTarget?, IManagedGameHost>)((game, thread) =>
                {
                    var destination = originalFactory(game, thread);
                    replacement.SetupGet(value => value.Game).Returns(game);
                    replacement.SetupGet(value => value.Thread).Returns(destination.Thread);
                    replacement.SetupGet(value => value.Runner).Returns(destination.Runner);
                    replacement.SetupGet(value => value.Activation).Returns(destination.Activation);
                    replacement.Setup(value => value.ActivateAsync(It.IsAny<IReadOnlyCollection<IMessage>>()))
                        .Returns(async (IReadOnlyCollection<IMessage> messages) =>
                        {
                            entered.SetResult();
                            await release.Task.WaitAsync(TimeSpan.FromSeconds(10));
                            if (activationFails) throw activationError;
                            await destination.ActivateAsync(messages);
                        });
                    host.Send(RuntimeFixture.Message("game", 7));
                    return replacement.Object;
                }));
            new RegisterIoCDependencyRebalancing().Execute();
            new RegisterIoCDependencyThreadRemoval().Execute();
        }

        using var current = new GameScope(overrides).Enter();
        var rebalance = Ioc.Resolve<Task>("Server.RemoveThread", member.Id);
        try
        {
            Assert.Same(entered.Task, await Task.WhenAny(entered.Task, rebalance).WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.Same(origin, host.Thread);
            Assert.Equal(MovingHostPhase.Instance, host.State);
            Assert.Throws<ServerOverloadedException>(() => host.Send(RuntimeFixture.Message("game", 99)));
            Assert.Throws<InvalidOperationException>(() => { _ = host.CancelTransfer(); });
        }
        finally { release.TrySetResult(); }

        if (activationFails)
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => rebalance.WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.Same(activationError, error);
        }
        else await rebalance.WaitAsync(TimeSpan.FromSeconds(10));

        replacement.Verify(value => value.ActivateAsync(It.IsAny<IReadOnlyCollection<IMessage>>()), Times.Once);
        Assert.Same(activationFails ? origin : target, host.Thread);
        Assert.Same(host, fixture.Runtime.Find("game"));
        Assert.Equal(RunningHostPhase.Instance, host.State);
        host.Send(RuntimeFixture.Message("game", 8));
        await host.Enqueue(() => { }).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(new[] { 7, 8 }, fixture.Seen.Select(entry => entry.Value));
        await Assert.ThrowsAsync<InvalidOperationException>(() => host.RelocateAsync(replacement.Object));
    }

    [Fact]
    public async Task Adding_Fourth_Thread_Moves_Only_Remapped_Games_And_Keeps_Hosts_Stable()
    {
        await using var fixture = new RuntimeFixture(3);
        Configure(fixture);
        var hosts = Enumerable.Range(0, 20).Select(i => fixture.Runtime.Start($"game-{i}")).ToArray();
        var originalThreads = hosts.ToDictionary(host => host.Id, host => host.Thread);
        var originalItems = new System.Collections.Concurrent.ConcurrentDictionary<string, IGameItem>();
        await Task.WhenAll(hosts.Select(host => host.Enqueue(() => originalItems[host.Id] =
            Ioc.Resolve<IGameItem>(ItemDependencies.Create, "Ship", "s", new[] { KeyValuePair.Create("Fuel", (object)5) }.AsEnumerable()))));
        foreach (var host in hosts) host.Send(RuntimeFixture.Message(host.Id, 1));
        var added = await fixture.Resolve<Task<IServerThread>>("Server.AddThread").WaitAsync(TimeSpan.FromSeconds(10));
        var moved = hosts.Where(host => !ReferenceEquals(host.Thread, originalThreads[host.Id])).ToArray();
        Assert.NotEmpty(moved);
        Assert.True(moved.Length < hosts.Length);
        await Task.WhenAll(hosts.Select(host => host.Enqueue(() =>
        {
            var item = Ioc.Resolve<IGameWorld>(GameWorldDependencies.Context).Storage.Get("s");
            Assert.Equal(5, item.GetProperty("Fuel"));
            if (!moved.Contains(host)) Assert.Same(originalItems[host.Id], item);
        })));
        foreach (var host in hosts)
        {
            Assert.Same(host, fixture.Runtime.Find(host.Id));
            Assert.Same(fixture.Resolve<IServerThread>(RoutingDependencies.Thread, host.Id), host.Thread);
            host.Send(RuntimeFixture.Message(host.Id, 2));
        }
        await Task.WhenAll(hosts.Select(host => host.Enqueue(() => { })));
        Assert.All(moved, host => Assert.Same(added, host.Thread));
        Assert.All(hosts, host => Assert.Equal(new[] { 1, 2 }, fixture.Seen.Where(entry => entry.Game == host.Id).Select(entry => entry.Value)));
        Assert.Throws<ArgumentException>(() => fixture.Resolve<object>("Server.AddThread", 1));
    }
}
