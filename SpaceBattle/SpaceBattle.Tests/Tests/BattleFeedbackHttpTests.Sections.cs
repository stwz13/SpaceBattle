using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using App;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleFeedbackHttpTests
{
    [Fact]
    public async Task Registered_Sections_Respect_Public_And_Player_Visibility_Through_Http()
    {
        var turns = new TaskCompletionSource<ProgramTurn>(TaskCreationOptions.RunContinuationsAsynchronously);
        var archive = new SnapshotBattleResultStore(new MemorySnapshotStore(new()));
        archive.Save("archived", new BattleOutcome(true, true, "p1"));
        await using var factory = new Factory
        {
            Archive = archive,
            RegisterProjections = services =>
            {
                services.AddShared<IStateSectionProvider<BattleObservation>>(new StateSectionProbe<BattleObservation>(
                    "summary", state => JsonSerializer.SerializeToElement(new { count = state.Items.Count })));
                services.AddShared<IStateSectionProvider<BattleObservation>>(new StateSectionProbe<BattleObservation>("ignored", _ => null));
                services.AddShared<IStateSectionProvider<BattleObservation>>(new StateSectionProbe<BattleObservation>("undefined", _ => default(JsonElement)));
                services.AddShared<IStateSectionProvider<IReadableGameItem>>(new StateSectionProbe<IReadableGameItem>(
                    "reserve", item => JsonSerializer.SerializeToElement(item.GetProperty("PrivateReserve"))));
                services.AddShared<IPlayerProgramLanguage>(new ProjectionProbeLanguage(turns));
            }
        };
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        using var spectator = Player(factory, "p1", "archived");
        using var wrongGame = Player(factory, "p1", "outside");
        var game = await Start(factory, first, second);
        await game.Enqueue(() =>
        {
            var state = Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);
            state.Get("s1").SetProperty("PrivateReserve", 10);
            state.Get("s2").SetProperty("PrivateReserve", 89);
        }).WaitAsync(Timeout);

        var observation = await second.GetFromJsonAsync<JsonElement>(Path + "/state");
        Assert.Equal(2, observation.GetProperty("items").GetArrayLength());
        var section = Assert.Single(observation.GetProperty("sections").EnumerateObject());
        Assert.Equal("summary", section.Name);
        Assert.Equal(2, section.Value.GetProperty("count").GetInt32());
        Assert.False(observation.GetProperty("items")[0].TryGetProperty("sections", out _));
        using var unreadable = await wrongGame.GetAsync(Path + "/state");
        Assert.Equal(HttpStatusCode.Forbidden, unreadable.StatusCode);

        using var upload = await first.PutAsync("/players/me/program/projection-language", new StringContent("turn"));
        upload.EnsureSuccessStatusCode();
        using var run = await first.PostAsync(Path + "/program/run", null);
        var order = await ReadLocation(run);
        Assert.Equal(OrderExecutionStatus.Executed, (await Settled(first, order)).Status);
        var turn = await turns.Task.WaitAsync(Timeout);
        var ship = Assert.Single(turn.Ships);
        Assert.Equal("s1", ship.Id);
        Assert.Equal(10, Assert.Single(ship.Sections!).Value.GetInt32());
        var serialized = JsonSerializer.SerializeToElement(turn, JsonSerializerOptions.Web);
        Assert.Equal(10, serialized.GetProperty("ships")[0].GetProperty("sections").GetProperty("reserve").GetInt32());

        await game.PauseAndSnapshot().WaitAsync(Timeout);
        try
        {
            using var paused = await first.GetAsync(Path + "/state");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, paused.StatusCode);
        }
        finally { await game.Resume().WaitAsync(Timeout); }
        var closed = await spectator.GetFromJsonAsync<JsonElement>("/games/archived/state");
        Assert.False(closed.TryGetProperty("sections", out _));
    }

    [Fact]
    public void Empty_Sections_Are_Omitted_And_Invalid_Names_Are_Rejected()
    {
        var observation = JsonSerializer.SerializeToElement(new BattleObservation(null, []), JsonSerializerOptions.Web);
        var turn = JsonSerializer.SerializeToElement(new ProgramShip("s1", "Ship", null, null, null, null), JsonSerializerOptions.Web);
        Assert.False(observation.TryGetProperty("sections", out _));
        Assert.False(turn.TryGetProperty("sections", out _));

        Assert.Throws<ArgumentNullException>(() => RegisterIoCDependencyBattleObservation.ProjectWith(null!));
        Assert.Throws<ArgumentException>(() => RegisterIoCDependencyBattleObservation.ProjectWith([new StateSectionProbe<BattleObservation>("", _ => null)]));
        var one = new StateSectionProbe<BattleObservation>("same", _ => null);
        Assert.Throws<ArgumentException>(() => RegisterIoCDependencyBattleObservation.ProjectWith([one, one]));
    }
}
