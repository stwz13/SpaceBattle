using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Dashboard;
using SpaceBattle.Lib;

namespace SpaceBattle.PluginTests;

public sealed class DashboardRuntimeStateTests
{
    [Fact]
    public async Task Dashboard_Publishes_Running_Stopping_And_Stopped_Worker_States()
    {
        await using var host = LocalHostModulesHttpTests.DashboardHost();
        using var client = host.CreateClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var server = Assert.IsAssignableFrom<IServer>(host.Services.GetRequiredService<IServerApplication>().Runtime.Server);
        var member = server.Threads.First();
        Assert.Equal("Created", DashboardRuntimeState.Worker(member.Thread, null));

        await WaitForState(client, member.Id, "Running", "Running", timeout.Token);

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        member.Thread.Add(new CallbackCommand(() =>
        {
            entered.TrySetResult();
            release.Wait(timeout.Token);
        }));

        Task stopped;
        try
        {
            await entered.Task.WaitAsync(timeout.Token);
            member.Thread.HardStop();
            stopped = server.SoftStop();
            await WaitForState(client, member.Id, "Stopping", "Stopping", timeout.Token);
        }
        finally { release.Set(); }

        await stopped.WaitAsync(timeout.Token);
        await WaitForState(client, member.Id, "Stopped", "Stopped", timeout.Token);
    }

    private static async Task WaitForState(HttpClient client, string memberId, string serverState, string workerState,
        CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(50));
        do
        {
            var snapshot = await client.GetFromJsonAsync<JsonElement>("/dashboard/api", cancellationToken);
            var runtime = snapshot.GetProperty("runtime");
            if (runtime.ValueKind == JsonValueKind.Null || runtime.GetProperty("state").GetString() != serverState) continue;

            var worker = Assert.Single(runtime.GetProperty("workers").EnumerateArray(),
                candidate => candidate.GetProperty("id").GetString() == memberId);
            if (worker.GetProperty("state").GetString() == workerState) return;
        }
        while (await timer.WaitForNextTickAsync(cancellationToken));
    }
}
