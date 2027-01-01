using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public sealed partial class StartingFleetHttpTests
{
    private const string ProgramBattle = """
        {"parameters":{"Programs.Automatic":true,"Fleet.Starting":{"fleets":{"p1":["fighter"],"p2":["fighter"]}}}}
        """;

    [Fact]
    public async Task Program_Only_Host_Rejects_Manual_Inputs_Even_Outside_A_Program_Battle()
    {
        await using var standard = new Factory();
        await using var strict = standard.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PlayerPrograms:Automatic:Only"] = "true",
            }));
            builder.ConfigureServices((context, services) => new AutomaticProgramBattleHostModule().Configure(services, context.Configuration));
        });
        using var player = strict.CreateClient();
        player.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", AuthenticationTests.Token("p1", GameId));
        using var order = await player.PostAsJsonAsync("/messages", new { gameId = GameId, command = "FleetOrder" });
        using var turn = await player.PostAsync($"/games/{GameId}/program/run", null);

        Assert.Equal(HttpStatusCode.Forbidden, order.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, turn.StatusCode);
    }

    [Fact]
    public async Task Program_Battle_Requires_Starting_Fleets()
    {
        await using var factory = AutomaticFactory(new AutomaticTestLanguage());
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        await OpenLobby(first);
        var revision = await Agree(first, second, """{"parameters":{"Programs.Automatic":true}}""");

        using var response = await first.PostAsync(Rules + $"/{revision}/start", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("стартовые флоты", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, false, "automatic-program-battle-v1")]
    [InlineData(false, true, "Programs.Automatic")]
    public async Task Automatic_Battle_Start_Requires_Both_The_Package_And_Setting(bool automatic, bool hasPackage, string missing)
    {
        await using var factory = AutomaticFactory(new AutomaticTestLanguage());
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        await OpenLobby(first);
        var rules = automatic ? ProgramBattle : """{"parameters":{"Fleet.Starting":{"fleets":{"p1":["fighter"],"p2":["fighter"]}}}}""";
        var revision = await Propose(first, rules, hasPackage ? ["automatic-program-battle-v1"] : []);
        await Respond(first, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Respond(second, $"{revision}/confirm", HttpStatusCode.NoContent);

        using var response = await first.PostAsync(Rules + $"/{revision}/start", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains(missing, await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_Host_Package_Is_Listed_And_Cannot_Be_Shadowed_By_A_Configured_Or_Uploaded_Dll()
    {
        const string package = "automatic-program-battle-v1";
        const string token = "test-operator";
        await using var configured = AutomaticFactory(new AutomaticTestLanguage());
        await using var factory = configured.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Server:GamePlugins:AdminToken"] = token })));
        using var client = factory.CreateClient();
        using var listed = await client.GetAsync($"/rule-library/plugins/{package}");
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        var metadata = await listed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(package, metadata.GetProperty("name").GetString());
        Assert.True(metadata.GetProperty("requiresGameStart").GetBoolean());

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var upload = await client.PutAsync($"/rule-library/plugins/{package}", null);
        Assert.Equal(HttpStatusCode.Conflict, upload.StatusCode);

        var services = factory.Services;
        var catalog = services.GetRequiredService<IGamePluginCatalog>();
        services.GetRequiredService<IConfiguration>()[$"Server:GamePlugins:Packages:{package}"] = "another.dll";
        Assert.Contains(package, Assert.Throws<InvalidOperationException>(() => catalog.Load(package)).Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_Invalid_Automatic_Rule_Does_Not_Create_A_Proposal()
    {
        await using var factory = AutomaticFactory(new AutomaticTestLanguage());
        using var first = Player(factory, "p1");
        await OpenLobby(first);
        using var invalid = Json("""{"parameters":{"Programs.Automatic":false}}""");

        using var response = await first.PutAsync(Rules, invalid);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain(factory.BattleApplication.Runtime.Games, game => game.Id == GameId);
    }

    [Fact]
    public async Task A_Faulted_Program_Does_Not_Prevent_The_Opponent_Taking_A_Turn()
    {
        var execution = new AutomaticTestLanguage();
        await using var factory = AutomaticFactory(execution);
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        await OpenLobby(first);
        await UploadProgram(first, "failure");
        await UploadProgram(second, "move");
        var revision = await Agree(first, second, ProgramBattle);
        await Respond(first, $"{revision}/start", HttpStatusCode.NoContent);

        using var timeout = new CancellationTokenSource(Timeout);
        var moved = false;
        do
        {
            await factory.Game.Enqueue(() =>
            {
                Assert.Equal(new Vector(0, 0), Items().Get("fleet-1-1").GetProperty("Position"));
                moved = !new Vector(20, 0).Equals(Items().Get("fleet-2-1").GetProperty("Position"));
            }).WaitAsync(timeout.Token);
            if (!moved) await Task.Delay(20, timeout.Token);
        } while (!moved);
        Assert.Contains(("p1", "failure"), execution.Calls);
        Assert.Contains(("p2", "move"), execution.Calls);
    }

    [Fact]
    public async Task Taking_A_Snapshot_Cancels_The_In_Flight_Round_Without_Applying_Its_Partial_Orders()
    {
        var execution = new AutomaticTestLanguage();
        await using var factory = AutomaticFactory(execution);
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        await OpenLobby(first);
        await UploadProgram(first, "blocked");
        await UploadProgram(second, "move");
        var revision = await Agree(first, second, ProgramBattle);
        await Respond(first, $"{revision}/start", HttpStatusCode.NoContent);
        await execution.BothCalled.Task.WaitAsync(Timeout);
        var game = factory.Game;
        await game.PauseAndSnapshot().WaitAsync(Timeout);
        try
        {
            await execution.Cancelled.Task.WaitAsync(Timeout);
            await game.Execute(() =>
            {
                Assert.Equal(new Vector(0, 0), Items().Get("fleet-1-1").GetProperty("Position"));
                Assert.Equal(new Vector(20, 0), Items().Get("fleet-2-1").GetProperty("Position"));
            }).WaitAsync(Timeout);
        }
        finally { await game.Resume().WaitAsync(Timeout); }
    }

    [Fact]
    public async Task Starting_Requires_Both_Programs_And_Only_Program_Orders_Reach_The_Battle()
    {
        var execution = new AutomaticTestLanguage();
        await using var factory = AutomaticFactory(execution);
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        using var anonymous = factory.CreateClient();
        using var denied = await anonymous.GetAsync("/players/me/program");
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        var before = await first.GetFromJsonAsync<JsonElement>("/players/me/program");
        Assert.Equal(JsonValueKind.Null, before.GetProperty("language").ValueKind);
        await OpenLobby(first);
        var revision = await Agree(first, second, ProgramBattle);
        await UploadProgram(first, "one");

        using var notReady = await first.PostAsync(Rules + $"/{revision}/start", null);
        var explanation = await notReady.Content.ReadAsStringAsync();
        Assert.True(notReady.StatusCode == HttpStatusCode.Conflict, explanation);
        Assert.Contains("p2", explanation, StringComparison.Ordinal);
        Assert.DoesNotContain(factory.BattleApplication.Runtime.Games, game => game.Id == GameId);

        await UploadProgram(second, "two");
        await Respond(first, $"{revision}/start", HttpStatusCode.NoContent);
        using var manual = await first.PostAsJsonAsync("/messages", new
        {
            gameId = GameId, command = "FleetOrder", args = new { id = "fleet-1-1", action = "Rotation" }
        });
        using var manualTurn = await second.PostAsync($"/games/{GameId}/program/run", null);
        Assert.Equal(HttpStatusCode.Forbidden, manual.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, manualTurn.StatusCode);

        await execution.BothCalled.Task.WaitAsync(Timeout);
        await WaitForMovement(factory.Game);
        Assert.Contains(("p1", "one"), execution.Calls);
        Assert.Contains(("p2", "two"), execution.Calls);
    }

    [Fact]
    public async Task Active_Battle_Transfers_The_Programs_And_Resumes_Without_Uploads_On_The_Destination()
    {
        var sourceExecution = new AutomaticTestLanguage();
        var targetExecution = new AutomaticTestLanguage();
        await using var source = AutomaticFactory(sourceExecution);
        await using var target = AutomaticFactory(targetExecution);
        using var first = Player(source, "p1");
        using var second = Player(source, "p2");
        using var targetPlayer = Player(target, "p1");
        await OpenLobby(first);
        await UploadProgram(first, "one");
        await UploadProgram(second, "two");
        var revision = await Agree(first, second, ProgramBattle);
        await Respond(first, $"{revision}/start", HttpStatusCode.NoContent);
        await sourceExecution.BothCalled.Task.WaitAsync(Timeout);
        await WaitForMovement(source.Game);
        await UploadProgram(first, "substitute");
        var blank = await targetPlayer.GetFromJsonAsync<JsonElement>("/players/me/program");
        Assert.Equal(JsonValueKind.Null, blank.GetProperty("language").ValueKind);
        var sourceHost = source.Game;

        await source.BattleApplication.Runtime.Transfer(GameId, target.BattleApplication.Runtime).WaitAsync(Timeout);
        await targetExecution.BothCalled.Task.WaitAsync(Timeout);

        Assert.Equal(MovedHostPhase.Instance, sourceHost.State);
        Assert.Equal(RunningHostPhase.Instance, target.Game.State);
        Assert.Contains(("p1", "one"), targetExecution.Calls);
        Assert.Contains(("p2", "two"), targetExecution.Calls);
        Assert.DoesNotContain(targetExecution.Calls, turn => turn.Source == "substitute");
        using var oldInput = await first.PostAsJsonAsync("/messages", new
        {
            gameId = GameId, command = "FleetOrder", args = new { id = "fleet-1-1", action = "Rotation" }
        });
        Assert.Equal(HttpStatusCode.Forbidden, oldInput.StatusCode);
    }

    private static Factory AutomaticFactory(AutomaticTestLanguage execution) =>
        new(spareGame: Guid.NewGuid().ToString("N"), configure: builder =>
        {
            builder.ConfigureServices((context, services) =>
            {
                new AutomaticProgramBattleHostModule().Configure(services, context.Configuration);
                services.AddShared<IPlayerProgramLanguage>(execution);
            });
        });

    private static async Task<long> Agree(HttpClient first, HttpClient second, string rules)
    {
        var revision = await Propose(first, rules, ["automatic-program-battle-v1"]);
        await Respond(first, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Respond(second, $"{revision}/confirm", HttpStatusCode.NoContent);
        return revision;
    }

    private static async Task UploadProgram(HttpClient player, string script)
    {
        using var body = new StringContent(script, Encoding.UTF8, "text/plain");
        using var response = await player.PutAsync("/players/me/program/automatic-test", body);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task WaitForMovement(IManagedGameHost game)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        var moved = false;
        do
        {
            await game.Enqueue(() => moved = !new Vector(0, 0).Equals(Items().Get("fleet-1-1").GetProperty("Position"))
                && !new Vector(20, 0).Equals(Items().Get("fleet-2-1").GetProperty("Position"))).WaitAsync(timeout.Token);
            if (!moved) await Task.Delay(20, timeout.Token);
        } while (!moved);
    }

    private sealed class AutomaticTestLanguage : IPlayerProgramLanguage
    {
        public string Name => "automatic-test";
        public ConcurrentQueue<(string Player, string Source)> Calls { get; } = new();
        public TaskCompletionSource BothCalled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<string> Run(string source, ProgramTurn turn, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls.Enqueue((turn.PlayerId, source));
            if (Calls.Select(value => value.Player).Distinct(StringComparer.Ordinal).Count() == 2) BothCalled.TrySetResult();
            if (source == "failure") throw new PlayerProgramException("The test program failed.");
            if (source == "blocked")
            {
                try { await Task.Delay(System.Threading.Timeout.InfiniteTimeSpan, cancellationToken); }
                finally { Cancelled.TrySetResult(); }
            }
            return JsonSerializer.Serialize(new { id = turn.Data["ships"][0].GetProperty("id").GetString(), action = "Movement" });
        }
    }
}
