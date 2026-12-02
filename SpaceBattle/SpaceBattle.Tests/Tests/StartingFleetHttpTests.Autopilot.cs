using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class StartingFleetHttpTests
{
    private const string Autopilot = "/games/" + GameId + "/program/autopilot";
    private const string ManualProgram = "/games/" + GameId + "/program/run";
    private const string AutoLanguage = "autopilot-test";
    private const string RotationOrder = """{"id":"fleet-1-1","action":"Rotation"}""";

    [Fact]
    public async Task Autopilot_Executes_Repeated_Turns_And_Is_Private_To_The_Player()
    {
        await using var factory = WithAutopilot((_, _) => Task.FromResult(RotationOrder));
        using var anonymous = factory.CreateClient();
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(16));

        using var denied = await anonymous.GetAsync(Autopilot, timeout.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        using var wrongGame = await first.GetAsync(Autopilot.Replace(GameId, "other-match"), timeout.Token);
        Assert.Equal(HttpStatusCode.Forbidden, wrongGame.StatusCode);
        await AssertAutopilotResponse(first, HttpMethod.Put, HttpStatusCode.Conflict, timeout.Token);
        await UploadAutopilot(first, timeout.Token);
        await AssertAutopilotResponse(first, HttpMethod.Put, HttpStatusCode.Conflict, timeout.Token);
        await StartAutopilotBattle(first, second);

        await AssertAutopilotResponse(first, HttpMethod.Put, HttpStatusCode.OK, timeout.Token);
        await AssertAutopilotResponse(first, HttpMethod.Put, HttpStatusCode.OK, timeout.Token);
        using var manual = await first.PostAsync(ManualProgram, null, timeout.Token);
        Assert.Equal(HttpStatusCode.Conflict, manual.StatusCode);
        Assert.False((await GetAutopilot(second, timeout.Token)).Enabled);

        var active = await WaitForAutopilot(first, view => view.Turns >= 2, timeout.Token);
        Assert.True(active.Enabled);
        Assert.Equal("queued", active.Status);
        var order = Assert.IsType<Guid>(active.OrderId);
        while (true)
        {
            var receipt = await first.GetFromJsonAsync<JsonElement>($"/games/{GameId}/orders/{order}", timeout.Token);
            if (receipt.GetProperty("status").GetString() == "Executed") break;
            Assert.Contains(receipt.GetProperty("status").GetString(), new[] { "Queued", "Running" });
            await Task.Delay(40, timeout.Token);
        }
        using var rivalReceipt = await second.GetAsync($"/games/{GameId}/orders/{order}", timeout.Token);
        Assert.Equal(HttpStatusCode.NotFound, rivalReceipt.StatusCode);
        await AssertAutopilotResponse(first, HttpMethod.Delete, HttpStatusCode.OK, timeout.Token);
        Assert.False((await GetAutopilot(first, timeout.Token)).Enabled);
    }

    [Fact]
    public async Task An_Automatic_Order_Is_Discarded_When_The_Mode_Is_Disabled_During_Execution()
    {
        var automatic = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var launches = 0;
        await using var factory = WithAutopilot(async (_, token) =>
        {
            if (Interlocked.Increment(ref launches) != 1) return "null";
            automatic.TrySetResult();
            await release.Task.WaitAsync(token);
            return RotationOrder;
        });
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(16));
        await StartAutopilotBattle(first, second);
        await UploadAutopilot(first, timeout.Token);
        await AssertAutopilotResponse(first, HttpMethod.Put, HttpStatusCode.OK, timeout.Token);
        await automatic.Task.WaitAsync(timeout.Token);
        await AssertAutopilotResponse(first, HttpMethod.Delete, HttpStatusCode.OK, timeout.Token);
        await AssertAutopilotResponse(first, HttpMethod.Put, HttpStatusCode.Conflict, timeout.Token);
        using var busy = await first.PostAsync(ManualProgram, null, timeout.Token);
        Assert.Equal(HttpStatusCode.Conflict, busy.StatusCode);
        release.TrySetResult();
        while (true)
        {
            using var manual = await first.PostAsync(ManualProgram, null, timeout.Token);
            if (manual.StatusCode == HttpStatusCode.NoContent) break;
            Assert.Equal(HttpStatusCode.Conflict, manual.StatusCode);
            await Task.Delay(40, timeout.Token);
        }

        Assert.Equal(0, (await GetAutopilot(first, timeout.Token)).Turns);
        await factory.Game.Enqueue(() => Assert.Equal(new Angle(0), Items().Get("fleet-1-1").GetProperty("Direction")))
            .WaitAsync(timeout.Token);
        Assert.Equal(2, Volatile.Read(ref launches));
    }

    [Fact]
    public async Task The_Mode_Ends_When_The_Battle_Finishes_During_An_Automatic_Turn()
    {
        var automatic = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var factory = WithAutopilot(async (_, token) =>
        {
            automatic.TrySetResult();
            await release.Task.WaitAsync(token);
            return RotationOrder;
        });
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(16));
        await StartAutopilotBattle(first, second);
        await UploadAutopilot(first, timeout.Token);
        await AssertAutopilotResponse(first, HttpMethod.Put, HttpStatusCode.OK, timeout.Token);
        await automatic.Task.WaitAsync(timeout.Token);
        await factory.Game.Enqueue(() => Items().Get("fleet-2-1").SetProperty(nameof(IDestructible.Destroyed), true))
            .WaitAsync(timeout.Token);
        while (true)
        {
            var state = await first.GetFromJsonAsync<BattleObservation>($"/games/{GameId}/state", timeout.Token);
            if (state?.Progress?.IsFinished == true) break;
            await Task.Delay(40, timeout.Token);
        }
        release.TrySetResult();
        var stopped = await WaitForAutopilot(first, view => !view.Enabled, timeout.Token);
        Assert.Equal("finished", stopped.Status);
        Assert.Equal(0, stopped.Turns);
        Assert.Null(stopped.OrderId);
    }

    [Theory]
    [InlineData("skip", "skipped", true, 1)]
    [InlineData("broken", "failed", false, 0)]
    [InlineData("busy", "retrying", true, 0)]
    [InlineData("noShips", "noShips", false, 0)]
    [InlineData("missing", "finished", false, 0)]
    [InlineData("unexpected", "failed", false, 0)]
    public async Task Autopilot_Reports_Turn_Outcomes(string result, string status, bool enabled, long turns)
    {
        await using var factory = WithAutopilot((_, _) => result switch
        {
            "skip" => Task.FromResult("null"),
            "broken" => Task.FromResult("this is not a program order"),
            "busy" => throw new ProgramSandboxUnavailableException("Temporarily unavailable."),
            "noShips" => throw new UnauthorizedAccessException(),
            "missing" => throw new KeyNotFoundException(),
            _ => throw new NotSupportedException()
        });
        using var first = Player(factory, "p1");
        using var second = Player(factory, "p2");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(14));
        await StartAutopilotBattle(first, second);
        await UploadAutopilot(first, timeout.Token);
        await AssertAutopilotResponse(first, HttpMethod.Put, HttpStatusCode.OK, timeout.Token);
        var view = await WaitForAutopilot(first, current => current.Status == status, timeout.Token);
        Assert.Equal(enabled, view.Enabled);
        Assert.Equal(turns, view.Turns);
    }

    private static Factory WithAutopilot(Func<ProgramTurn, CancellationToken, Task<string>> run) => new(compose: services =>
    {
        services.AddSingleton<IPlayerProgramLanguage>(new AutopilotTestLanguage(run));
        services.AddSingleton<IBattleResultStore>(new SnapshotBattleResultStore(new MemorySnapshotStore(new())));
    });

    private static async Task StartAutopilotBattle(HttpClient first, HttpClient second)
    {
        await OpenLobby(first);
        var revision = await Propose(first, Proposal);
        await Respond(first, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Respond(second, $"{revision}/confirm", HttpStatusCode.NoContent);
        await Respond(first, $"{revision}/start", HttpStatusCode.NoContent);
        using var timeout = new CancellationTokenSource(Timeout);
        while (true)
        {
            var state = await first.GetFromJsonAsync<BattleObservation>($"/games/{GameId}/state", timeout.Token);
            if (state?.Progress?.HasStarted == true) return;
            await Task.Delay(40, timeout.Token);
        }
    }

    private static async Task UploadAutopilot(HttpClient client, CancellationToken token)
    {
        using var source = new StringContent("test", Encoding.UTF8, "text/plain");
        using var response = await client.PutAsync("/players/me/program/" + AutoLanguage, source, token);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private static async Task AssertAutopilotResponse(HttpClient client, HttpMethod method, HttpStatusCode status,
        CancellationToken token)
    {
        using var request = new HttpRequestMessage(method, Autopilot);
        using var response = await client.SendAsync(request, token);
        Assert.Equal(status, response.StatusCode);
    }

    private static async Task<AutopilotView> GetAutopilot(HttpClient client, CancellationToken token) =>
        Assert.IsType<AutopilotView>(await client.GetFromJsonAsync<AutopilotView>(Autopilot, token));

    private static async Task<AutopilotView> WaitForAutopilot(HttpClient client, Func<AutopilotView, bool> until,
        CancellationToken token)
    {
        while (true)
        {
            var state = await GetAutopilot(client, token);
            if (until(state)) return state;
            await Task.Delay(45, token);
        }
    }

    private sealed record AutopilotView(bool Enabled, long Turns, string Status, Guid? OrderId);

    private sealed class AutopilotTestLanguage(Func<ProgramTurn, CancellationToken, Task<string>> run) : IPlayerProgramLanguage
    {
        public string Name => AutoLanguage;
        public Task<string> Run(string source, ProgramTurn turn, CancellationToken cancellationToken) => run(turn, cancellationToken);
    }
}
