using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class LiveRulesBoundaryTests
{
    private readonly Mock<IGameRegistry> _games = new();
    private readonly Mock<IManagedGameHost> _host = new();
    private GameActionRules? _current = new(new Dictionary<string, string[]>());

    private LiveRuleChanges Changes()
    {
        _games.Setup(g => g.Find("game")).Returns(_host.Object);
        _host.Setup(h => h.Enqueue(It.IsAny<Action>())).Returns((Action action) =>
        {
            action();
            return Task.CompletedTask;
        });
        var library = new GameRuleLibrary(Mock.Of<IGamePluginCatalog>());
        return new LiveRuleChanges(_games.Object, library.Prepare, GameRuleParameterCatalog.Empty,
            () => new GameRuleRuntimeState(_current, ["alice"], []), (_, _) => { }, new UnanimousRuleConfirmation());
    }

    [Fact]
    public async Task Current_returns_active_rules_until_an_authorized_player_proposes_new_parameters()
    {
        var changes = Changes();
        var original = JsonSerializer.SerializeToElement(await changes.Current("game", "alice"));
        Assert.Equal(JsonValueKind.Null, original.GetProperty("revision").ValueKind);
        var proposed = new GameActionRules(new Dictionary<string, string[]>(),
            new Dictionary<string, JsonElement> { ["speed"] = JsonSerializer.SerializeToElement(2) });
        var revision = await changes.Propose("game", "alice", proposed);
        var draft = JsonSerializer.SerializeToElement(await changes.Current("game", "alice"), JsonSerializerOptions.Web);
        Assert.Equal(revision, draft.GetProperty("revision").GetGuid());
        Assert.Equal(2, draft.GetProperty("rules").GetProperty("parameters").GetProperty("speed").GetInt32());
        Assert.Empty(_current!.Parameters);
    }

    [Fact]
    public async Task Only_a_participant_in_a_managed_game_with_rules_can_read_a_proposal()
    {
        var changes = Changes();
        _games.Setup(g => g.Find("other")).Returns(Mock.Of<IGameHost>());
        await Assert.ThrowsAsync<InvalidOperationException>(() => changes.Current("other", "alice"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => changes.Current("game", "bob"));
        _current = null;
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => changes.Current("game", "alice"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reserved_or_running_game_id_cannot_be_reused_for_a_lobby(bool reserved)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        var server = new Mock<IServerApplication>();
        var tokens = new Mock<IPlayerTokenValidator>();
        tokens.Setup(t => t.Validate("valid")).ReturnsAsync(new PlayerIdentity("alice", "game", false));
        server.SetupGet(s => s.Tokens).Returns(tokens.Object);
        if (reserved) server.As<IGameIdAdmission>().Setup(a => a.Denial("game")).Returns("reserved");
        var runtime = new Mock<IGameRuntime>();
        _host.SetupGet(h => h.Id).Returns("game");
        runtime.SetupGet(r => r.Games).Returns([_host.Object]);
        server.SetupGet(s => s.Runtime).Returns(runtime.Object);
        var rooms = new Mock<IGameRuleRooms>(MockBehavior.Strict);
        builder.Services.AddShared(rooms.Object);
        builder.Services.AddShared(server.Object);
        builder.Services.AddShared<IGameInputFacade>(GameInputFacade.Default);
        builder.Services.AddShared(Changes());
        await using var app = builder.Build();
        GameRuleEndpoints.Map(app);
        new LiveRuleEndpoints().Map(app);
        await app.StartAsync();
        using var client = app.GetTestClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "valid");
        using var response = await client.PostAsJsonAsync("/games/game/rules/lobby", new[] { "alice" });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(reserved ? "reserved" : "already running", await response.Content.ReadAsStringAsync());
        using var missing = await client.PutAsJsonAsync("/games/game/rules/live", new { actions = new { } });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Contains("explicit list", await missing.Content.ReadAsStringAsync());
        rooms.VerifyNoOtherCalls();
    }
}
