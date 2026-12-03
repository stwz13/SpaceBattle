using System.Text.Json.Nodes;
using App;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class GameSnapshotExtensionTests
{
    private const string Section = "counter";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Named_Sections_Are_Saved_And_Restored_In_Each_Games_Scope()
    {
        await using var source = new RuntimeFixture(1);
        var first = source.Runtime.Start("first");
        var second = source.Runtime.Start("second");
        await first.Execute(() =>
        {
            RegisterIoCDependencyGameSnapshotExtension.RegisterSave(Section, () => JsonValue.Create(3));
            RegisterIoCDependencyGameSnapshotExtension.RegisterSave("omitted", () => null);
            Assert.Throws<ArgumentException>(() =>
                RegisterIoCDependencyGameSnapshotExtension.RegisterSave(Section, () => null));
        }).WaitAsync(Timeout);
        await second.Execute(() =>
            RegisterIoCDependencyGameSnapshotExtension.RegisterSave(Section, () => JsonValue.Create(7))).WaitAsync(Timeout);
        var store = new MemorySnapshotStore(new());
        await source.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
        var extensions = JsonNode.Parse(store.Load("first"))!["extensions"]!.AsObject();
        Assert.Equal(3, extensions[Section]!.GetValue<int>());
        Assert.False(extensions.ContainsKey("omitted"));

        await using var target = new RuntimeFixture(1);
        using (target.Scope.Enter())
        {
            RegisterIoCDependencyGameSnapshotExtension.RegisterRestore(Section, section =>
            {
                var gameId = Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context).Id;
                var value = section.GetValue<int>();
                return new CallbackCommand(() =>
                {
                    RegisterIoCDependencyGameSnapshotExtension.RegisterSave(Section, () => JsonValue.Create(value));
                    target.Seen.Enqueue((gameId, value));
                });
            });
        }
        await target.Runtime.Restore(store).WaitAsync(Timeout);
        Assert.Equal(new[] { ("first", 3), ("second", 7) }, target.Seen.OrderBy(item => item.Game));
        var savedAgain = new MemorySnapshotStore(new());
        await target.Runtime.SnapshotAndStop(savedAgain).WaitAsync(Timeout);
        Assert.Equal(7, JsonNode.Parse(savedAgain.Load("second"))!["extensions"]![Section]!.GetValue<int>());
    }

    [Fact]
    public async Task Resuming_After_A_Snapshot_Restore_Step_Fails_Does_Not_Repeat_Successful_Steps()
    {
        await using var fixture = new RuntimeFixture(1);
        var restoreError = new InvalidOperationException("The section is temporarily unavailable.");
        var attempts = 0;
        using (fixture.Scope.Enter())
        {
            void AfterItems(string name, Action apply) =>
                RegisterIoCDependencyGameSnapshotExtension.RegisterRestore(name, _ => new CallbackCommand(() =>
                    Ioc.Resolve<ICommandReceiver>(SerializationDependencies.AfterRestoreItems).Receive(new CallbackCommand(apply))));

            AfterItems("first", () => fixture.Seen.Enqueue(("game", 1)));
            AfterItems("retry", () =>
            {
                if (++attempts == 1) throw restoreError;
                fixture.Seen.Enqueue(("game", 2));
            });
        }
        const string snapshot = """
            {"gameId":"game","items":[{"id":"s","kind":"Ship","properties":{"Fuel":{"type":"int","value":12}}}],
            "commands":[],"extensions":{"first":true,"retry":true}}
            """;
        var game = fixture.Resolve<Func<string, IManagedGame>>(RuntimeServiceDependencies.Restore)(snapshot);
        game.Paused = true;
        var host = fixture.Resolve<Func<IManagedGame, IServerThread?, IManagedGameHost>>(
            RuntimeServiceDependencies.HostFactory)(game, null);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => host.PauseAndSnapshot().WaitAsync(Timeout));
        Assert.Same(restoreError, error);
        await host.Resume().WaitAsync(Timeout);
        await host.Enqueue(() => Assert.Equal(12, Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context)
            .Storage.Get("s").GetProperty("Fuel"))).WaitAsync(Timeout);

        Assert.Equal(2, attempts);
        Assert.Equal(new[] { ("game", 1), ("game", 2) }, fixture.Seen);
        Assert.Empty(fixture.Errors.Handled);
    }
}
