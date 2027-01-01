using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;
using SpaceBattle.Plugins;

namespace SpaceBattle.Tests;

public sealed partial class StartingFleetHttpTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Snapshot_Waits_For_Release_And_Resume_Ignores_The_Previous_Round(bool resumeEarly, bool failRelease)
    {
        var language = new SessionLanguage { FailFirstRelease = failRelease };
        await using var factory = SessionFactory(language);
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        await StartSessionGame(first, second, ProgramBattle);
        await language.FirstRound.Task.WaitAsync(Timeout);
        var game = factory.Game;
        var snapshot = game.PauseAndSnapshot();
        try
        {
            await language.BothClosing.Task.WaitAsync(Timeout);
            Assert.False(snapshot.IsCompleted);
            await game.Execute(() => Assert.Equal(MovingHostPhase.Instance, game.State)).WaitAsync(Timeout);
            if (resumeEarly)
            {
                await game.Resume().WaitAsync(Timeout);
                Assert.Equal(2, language.Opened.Count);
            }
        }
        finally { language.Release.TrySetResult(); }
        if (failRelease)
            await Assert.ThrowsAsync<ProgramSandboxUnavailableException>(() => snapshot.WaitAsync(Timeout));
        else Assert.Contains("frozen", await snapshot.WaitAsync(Timeout));
        if (!resumeEarly) await game.Resume().WaitAsync(Timeout);
        await language.Resumed.Task.WaitAsync(Timeout);
        language.LateOrder.TrySetResult("""{"id":"fleet-1-1","action":"Movement"}""");
        await language.NextRound.Task.WaitAsync(Timeout);
        await game.Execute(() =>
            Assert.Equal(new Vector(0, 0), Items().Get("fleet-1-1").GetProperty("Position"))).WaitAsync(Timeout);
        Assert.Equal(4, language.Opened.Count);
    }

    [Fact]
    public async Task Finished_Draw_Releases_Sessions_While_The_Result_Remains_Readable()
    {
        var language = new SessionLanguage();
        language.Release.SetResult();
        language.LateOrder.SetResult("null");
        await using var factory = SessionFactory(language);
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        var rules = JsonNode.Parse(ProgramBattle)!;
        rules["parameters"]!["Battle.Limits"] = new JsonObject { ["battleRounds"] = 2, ["projectileRounds"] = 1 };
        await StartSessionGame(first, second, rules.ToJsonString());
        await language.BothClosing.Task.WaitAsync(Timeout);
        var result = await first.GetFromJsonAsync<JsonObject>($"/games/{GameId}/result");
        Assert.True(result!["isFinished"]!.GetValue<bool>());
        Assert.Null(result["winner"]);
        Assert.Equal(2, language.Opened.Count);
    }

    [Fact]
    public async Task Configured_Language_Opens_A_Session_And_Runs_Manual_Turns_Separately()
    {
        var process = new LanguageProcess();
        await using var factory = new Factory(configure: builder =>
            builder.ConfigureServices(services => services.AddShared<IProgramProcess>(process)));
        var python = Assert.IsAssignableFrom<IPlayerProgramSessionLanguage>(
            factory.Services.GetServices<IPlayerProgramLanguage>().Single(language => language.Name == "python"));
        var turn = new ProgramTurn(GameId, "p1");
        await using var session = python.Open(GameId, "p1");
        Assert.Equal("null", await session.Run("program", turn, default));
        Assert.Equal("null", await python.Run("program", turn, default));
        Assert.Equal(2, process.Creates);
        Assert.Equal(1, process.Removals);
        await session.DisposeAsync();
        Assert.Equal(2, process.Removals);
    }

    [Fact]
    public async Task Restore_Rejects_Invalid_Frozen_Programs_Before_Opening_Any_Session()
    {
        var language = new SessionLanguage();
        language.LateOrder.SetResult("null");
        language.Release.SetResult();
        await using var source = SessionFactory(language);
        using var first = Player(source, "p1");
        using var second = Player(source, "p2");
        await StartSessionGame(first, second, ProgramBattle);
        var saved = await source.Game.PauseAndSnapshot().WaitAsync(Timeout);
        var destinationLanguage = new SessionLanguage();
        await using var destination = SessionFactory(destinationLanguage);
        using var ready = destination.CreateClient();
        var target = destination.BattleApplication.Runtime;
        foreach (var invalid in new[]
        {
            "{}", """{"p1":{},"other":{}}""",
            """{"p1":null,"p2":{"language":"session-test","source":"ok"}}""",
            """{"p1":{"language":" ","source":"ok"},"p2":{"language":"session-test","source":"ok"}}""",
            """{"p1":{"language":"session-test","source":""},"p2":{"language":"session-test","source":"ok"}}"""
        })
        {
            var state = JsonNode.Parse(saved)!;
            state["extensions"]!["pluginState"]!["Programs.Automatic"] = JsonNode.Parse(invalid);
            var store = new MemorySnapshotStore(new());
            store.Save(GameId, state.ToJsonString());
            var error = await Assert.ThrowsAsync<FormatException>(() => target.Restore(store).WaitAsync(Timeout));
            Assert.Contains("roster", error.Message);
            Assert.DoesNotContain(target.Games, host => host.Id == GameId);
            Assert.Empty(destinationLanguage.Opened);
        }
    }

    private sealed class LanguageProcess : IProgramProcess
    {
        public int Creates { get; private set; }
        public int Removals { get; private set; }
        public Task<(int ExitCode, string Output)> Run(string executable, IEnumerable<string> arguments, string input,
            int outputLimit, CancellationToken cancellationToken)
        {
            var args = arguments.ToArray();
            if (args[0] == "create") Creates++;
            if (args[0] == "rm") Removals++;
            return Task.FromResult((0, args[0] == "image" ? "sha256:trusted" : "null"));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Timeout_Or_Runtime_Error_Does_Not_Discard_The_Opponents_Order(bool timeout)
    {
        await using var factory = SessionFactory(new FaultyLanguage(timeout));
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        await StartSessionGame(first, second, ProgramBattle);
        using var deadline = new CancellationTokenSource(Timeout);
        var moved = false;
        do
        {
            await factory.Game.Execute(() =>
                moved = !new Vector(20, 0).Equals(Items().Get("fleet-2-1").GetProperty("Position"))).WaitAsync(deadline.Token);
            if (!moved) await Task.Delay(20, deadline.Token);
        } while (!moved);
    }

    private sealed class FaultyLanguage(bool timeout) : IPlayerProgramLanguage
    {
        public string Name => "session-test";
        public async Task<string> Run(string source, ProgramTurn turn, CancellationToken cancellationToken)
        {
            if (turn.PlayerId == "p2") return """{"id":"fleet-2-1","action":"Movement"}""";
            if (timeout) await Task.Delay(System.Threading.Timeout.Infinite, cancellationToken);
            throw new IOException("Language runtime failed.");
        }
    }

    private static Factory SessionFactory(IPlayerProgramLanguage language, string executionTimeout = "00:00:02") =>
        new(configure: builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PlayerPrograms:Docker:ExecutionTimeout"] = executionTimeout
            }));
            builder.ConfigureServices((context, services) =>
            {
                new AutomaticProgramBattleHostModule().Configure(services, context.Configuration);
                services.AddShared(language);
            });
        });

    private static async Task StartSessionGame(HttpClient first, HttpClient second, string rules)
    {
        await OpenLobby(first);
        foreach (var player in new[] { first, second })
        {
            using var body = new StringContent("frozen", Encoding.UTF8, "text/plain");
            using var response = await player.PutAsync("/players/me/program/session-test", body);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }
        var revision = await Agree(first, second, rules);
        await Respond(first, $"{revision}/start", HttpStatusCode.NoContent);
    }

    private sealed class SessionLanguage : IPlayerProgramSessionLanguage
    {
        private int _firstTurns, _newTurns, _closing;
        public bool FailFirstRelease { get; init; }
        public string Name => "session-test";
        public ConcurrentQueue<string> Opened { get; } = new();
        public TaskCompletionSource FirstRound { get; } = Signal();
        public TaskCompletionSource BothClosing { get; } = Signal();
        public TaskCompletionSource Release { get; } = Signal();
        public TaskCompletionSource Resumed { get; } = Signal();
        public TaskCompletionSource NextRound { get; } = Signal();
        public TaskCompletionSource<string> LateOrder { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private static TaskCompletionSource Signal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

        public IPlayerProgramSession Open(string game, string player)
        {
            Assert.Equal(GameId, game);
            var resumed = Opened.Contains(player);
            Opened.Enqueue(player);
            return new Session(this, resumed);
        }

        public Task<string> Run(string source, ProgramTurn turn, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("An automatic battle must open a session.");

        private sealed class Session(SessionLanguage language, bool resumed) : IPlayerProgramSession
        {
            public async Task<string> Run(string source, ProgramTurn turn, CancellationToken cancellationToken)
            {
                Assert.Equal("frozen", source);
                if (!resumed)
                {
                    if (Interlocked.Increment(ref language._firstTurns) == 2) language.FirstRound.TrySetResult();
                    return await language.LateOrder.Task.WaitAsync(Timeout);
                }
                var runs = Interlocked.Increment(ref language._newTurns);
                if (runs == 2) language.Resumed.TrySetResult();
                if (runs == 4) language.NextRound.TrySetResult();
                return "null";
            }

            public async ValueTask DisposeAsync()
            {
                var count = Interlocked.Increment(ref language._closing);
                if (count == 2) language.BothClosing.TrySetResult();
                await language.Release.Task.WaitAsync(Timeout);
                if (count == 1 && language.FailFirstRelease) throw new ProgramSandboxUnavailableException("Removal pending.");
            }
        }
    }
}
