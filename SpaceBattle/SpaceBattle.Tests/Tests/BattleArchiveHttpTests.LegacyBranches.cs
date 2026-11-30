using System.Net;
using System.Text.Json;
using App;
using SpaceBattle.Lib;
using GameCommand = SpaceBattle.Lib.ICommand;

namespace SpaceBattle.Tests;

public sealed partial class BattleArchiveHttpTests
{
    [Fact]
    public async Task A_Legacy_Snapshot_With_Only_Rules_Restores_And_Can_Be_Saved_Again()
    {
        await using var factory = new Factory();
        using var player = Player(factory, "p1");
        var snapshots = new MemorySnapshotStore(new());
        snapshots.Save(GameId, JsonSerializer.Serialize(new
        {
            gameId = GameId, items = Array.Empty<object>(), commands = Array.Empty<object>(),
            extensions = new { actionRules = new { actions = new { }, parameters = new { } } },
        }));
        await factory.Application.Runtime.Restore(snapshots).WaitAsync(Timeout);
        using var result = await player.GetAsync($"/games/{GameId}/result");
        Assert.Equal(HttpStatusCode.NotFound, result.StatusCode);

        var game = Game(factory);
        await game.Execute(() =>
        {
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<GameCommand>(SerializationDependencies.Snapshot));
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<GameCommand>(SerializationDependencies.Snapshot, "not a game", (Action<string>)(_ => { })));
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<GameCommand>(SerializationDependencies.Snapshot, game.Game, "not a sink"));
        }).WaitAsync(Timeout);
        using var snapshot = JsonDocument.Parse(await game.PauseAndSnapshot().WaitAsync(Timeout));
        var rules = snapshot.RootElement.GetProperty("extensions").GetProperty("actionRules");
        Assert.True(rules.TryGetProperty("actions", out _));
        Assert.False(rules.TryGetProperty("battleProgress", out _));
    }

    [Fact]
    public async Task Battle_Tick_Phases_Reject_Inputs_That_Are_Not_Item_Snapshots()
    {
        await using var factory = new Factory();
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        await Start(first, second);

        await Game(factory).Execute(() =>
        {
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<GameCommand>(WorldCollisionDependencies.Before));
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<GameCommand>(WorldCollisionDependencies.Before, "not a snapshot"));
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<GameCommand>(WorldCollisionDependencies.After, [null!]));
        }).WaitAsync(Timeout);
    }
}
