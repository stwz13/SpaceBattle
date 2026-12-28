using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.PluginTests;

public sealed class ChessProjectionHttpTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    [Fact]
    public async Task Published_Single_Dll_Runs_Chess_Orders_And_Restores_Their_State()
    {
        var storage = Path.Combine(AppContext.BaseDirectory, "chess-library", Guid.NewGuid().ToString("N"));
        Assert.False(File.Exists(Path.Combine(AppContext.BaseDirectory, "LegacyBattleHost.dll")));
        var store = new MemorySnapshotStore(new());

        await using (var source = new Factory(storage, "source-empty"))
        {
            using var admin = source.CreateClient();
            admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Factory.OperatorToken);
            using var binary = new ByteArrayContent(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "TestPlugins", "ChessProbe.dll")));
            using var uploaded = await admin.PutAsync("/rule-library/plugins/chess-probe-v1", binary);
            Assert.True(uploaded.StatusCode == HttpStatusCode.Created, await uploaded.Content.ReadAsStringAsync());
            using var metadata = await admin.GetAsync("/rule-library/plugins/chess-probe-v1");
            metadata.EnsureSuccessStatusCode();

            using var white = source.ClientFor("alice");
            using var black = source.ClientFor("bob");
            const string rules = "/games/chess/rules";
            using var lobby = await white.PostAsJsonAsync(rules + "/lobby", new[] { "alice", "bob" });
            Assert.Equal(HttpStatusCode.Created, lobby.StatusCode);
            using var proposal = await white.PutAsJsonAsync(rules, new { actions = new { }, plugins = new[] { "chess-probe-v1" } });
            proposal.EnsureSuccessStatusCode();
            await Succeeds(white.PostAsync(rules + "/1/confirm", null));
            await Succeeds(black.PostAsync(rules + "/1/confirm", null));
            await Succeeds(white.PostAsync(rules + "/1/start", null));

            using var pending = await white.GetAsync("/games/chess/result");
            Assert.Equal(HttpStatusCode.NotFound, pending.StatusCode);
            var game = source.App.Runtime.Games.Single(game => game.Id == "chess");
            await Move(black, "black", "e7", "e5");  // Out of turn.
            await Move(black, "white", "e2", "e4");  // Another player's seat.
            await Move(white, "white", "e2", "e5");  // Illegal pawn move.
            await game.Enqueue(() => { }).WaitAsync(Timeout);
            var untouched = Read(await game.PauseAndSnapshot().WaitAsync(Timeout));
            Assert.Equal("white", untouched["Turn"]!.GetValue<string>());
            Assert.Equal("white", untouched["Pieces"]!["e2"]!.GetValue<string>());
            Assert.Equal("black", untouched["Pieces"]!["e7"]!.GetValue<string>());
            Assert.Null(untouched["Pieces"]!["e4"]);
            Assert.Null(untouched["Pieces"]!["e5"]);
            await game.Resume().WaitAsync(Timeout);

            await Move(white, "white", "e2", "e4");
            await Move(black, "black", "e7", "e5");
            await Move(white, "white", "f2", "f4");
            await Move(black, "black", "e5", "f4");
            await game.Enqueue(() => { }).WaitAsync(Timeout);
            using var observation = await white.GetAsync("/games/chess/state");
            observation.EnsureSuccessStatusCode();
            var publicState = JsonNode.Parse(await observation.Content.ReadAsStringAsync())!.AsObject();
            Assert.Equal("white", publicState["turn"]!.GetValue<string>());
            Assert.Equal("black", publicState["pieces"]!["f4"]!.GetValue<string>());
            Assert.Null(publicState["items"]);
            using var result = await white.GetAsync("/games/chess/result");
            Assert.Equal(HttpStatusCode.OK, result.StatusCode);
            Assert.Equal("black", JsonNode.Parse(await result.Content.ReadAsStringAsync())!["capturedBy"]!.GetValue<string>());
            using var upload = await white.PutAsync("/players/me/program/probe-chess", new StringContent("read board"));
            upload.EnsureSuccessStatusCode();
            using var run = await white.PostAsync("/games/chess/program/run", null);
            Assert.Equal(HttpStatusCode.NoContent, run.StatusCode);
            var turn = await source.Program.Turn.Task.WaitAsync(Timeout);
            Assert.Equal("alice", turn.PlayerId);
            Assert.Equal("black", turn.Data["board"].GetProperty("pieces").GetProperty("f4").GetString());
            Assert.DoesNotContain("playerId", turn.Data.Keys);
            var saved = await source.App.Runtime.SnapshotAndStop(store).WaitAsync(Timeout);
            var state = Read(saved["chess"]);
            Assert.Equal("white", state["Turn"]!.GetValue<string>());
            Assert.Equal("white", state["Pieces"]!["e4"]!.GetValue<string>());
            Assert.Equal("black", state["Pieces"]!["f4"]!.GetValue<string>());
            Assert.Null(state["Pieces"]!["e5"]);
        }

        await using var target = new Factory(storage, "target-empty");
        using var restoredPlayer = target.ClientFor("alice");
        await target.App.Runtime.Restore(store).WaitAsync(Timeout);
        var restored = target.App.Runtime.Games.Single(game => game.Id == "chess");
        await Move(restoredPlayer, "white", "e4", "e5");
        await restored.Enqueue(() => { }).WaitAsync(Timeout);
        var after = Read(await restored.PauseAndSnapshot().WaitAsync(Timeout));
        Assert.Equal("black", after["Turn"]!.GetValue<string>());
        Assert.Equal("white", after["Pieces"]!["e5"]!.GetValue<string>());
        Assert.Equal("black", after["Pieces"]!["f4"]!.GetValue<string>());
    }

    private static JsonObject Read(string snapshot)
    {
        var ext = JsonNode.Parse(snapshot)!["extensions"]!;
        Assert.Equal("chess-probe-v1", Assert.Single(ext["gamePlugins"]!.AsArray())!.GetValue<string>());
        return ext["pluginState"]!["chess"]!.AsObject();
    }

    private static async Task Succeeds(Task<HttpResponseMessage> request)
    {
        using var response = await request.WaitAsync(Timeout);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }

    private static async Task Move(HttpClient client, string id, string from, string to)
    {
        using var response = await client.PostAsJsonAsync("/messages", new
        {
            gameId = "chess", command = "ChessMove", args = new { id, from, to }
        }).WaitAsync(Timeout);
        Assert.True(response.StatusCode == HttpStatusCode.Accepted, await response.Content.ReadAsStringAsync());
    }

    private sealed class Factory(string storage, string emptyGame) : WebApplicationFactory<HttpFixture>
    {
        public const string OperatorToken = "private-local-chess-probe-operator";
        public IServerApplication App => Services.GetRequiredService<IServerApplication>();

        public ProbeProgram Program { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder) =>
            builder.ConfigureLogging(logging => logging.ClearProviders().AddConsole())
                .ConfigureServices(services => services.AddShared<IPlayerProgramLanguage>(Program))
                .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Server:World:Games:0"] = emptyGame,
                ["Server:Jwt:Secret"] = "local-chess-probe-only-signing-key-not-for-deployments",
                ["Server:Authorization:AllowedCommands:2"] = "ChessMove",
                ["Server:Authorization:CommandTargets:ChessMove"] = "id",
                ["Server:Authorization:Players:alice:Commands:0"] = "ChessMove",
                ["Server:Authorization:Players:alice:Items:0"] = "white",
                ["Server:Authorization:Players:bob:Commands:0"] = "ChessMove",
                ["Server:Authorization:Players:bob:Items:0"] = "black",
                ["Server:GamePlugins:AdminToken"] = OperatorToken,
                ["Server:GamePlugins:Storage"] = storage,
                ["Server:Snapshots:SnapshotOnStop"] = "false",
                ["Server:Snapshots:RestoreOnStart"] = "false"
            }));

        public HttpClient ClientFor(string player)
        {
            var client = CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
                Services.GetRequiredService<IPlayerTokenIssuer>().Issue(player, "chess").AccessToken);
            return client;
        }
    }
    private sealed class ProbeProgram : IPlayerProgramLanguage
    {
        public string Name => "probe-chess";
        public TaskCompletionSource<ProgramTurn> Turn { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<string> Run(string source, ProgramTurn turn, CancellationToken cancellationToken)
        {
            Turn.TrySetResult(turn);
            return Task.FromResult("null");
        }
    }
}
