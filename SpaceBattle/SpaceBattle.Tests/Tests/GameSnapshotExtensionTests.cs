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
}
