using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using SpaceBattle.Http;

namespace SpaceBattle.Tests;

public class DashboardLoadLabTests
{
    private const string Runs = "/dashboard/lab/runs";
    private const string Key = "lab-test-key";

    [Fact]
    public async Task Serves_Load_Chart_Module_With_The_Dashboard_Access_Rules()
    {
        const string module = "/dashboard/lab-charts.mjs";
        await using var defaults = Defaults();
        await using var factory = WithLoadLab(defaults);
        using var anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new("https://localhost") });
        using var denied = await anonymous.GetAsync(module);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);

        using var client = Authorized(factory);
        using var response = await client.GetAsync(module);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/javascript", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("export function loadDiagnostics", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("inbox", "steady", "fifo", true)]
    [InlineData("messages", "ramp", "priority", false)]
    [InlineData("collisions", "burst", "priority", false)]
    public async Task Runs_Workload_And_Drains_Isolated_Workers(string workload, string profile, string queue, bool overload)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        await using var defaults = Defaults();
        await using var factory = WithLoadLab(defaults);
        using var client = Authorized(factory);
        using var submitted = await client.PostAsJsonAsync(Runs, new
        {
            workload, profile, queue, durationSeconds = 2, rate = overload ? 2000 : 180, workers = 1,
            capacity = overload ? 4 : 64, workMicroseconds = overload ? 1500 : 0
        }, timeout.Token);
        Assert.Equal(HttpStatusCode.Accepted, submitted.StatusCode);
        var uri = Assert.IsAssignableFrom<Uri>(submitted.Headers.Location).OriginalString;
        var result = await WaitForStop(client, uri, timeout.Token);
        var run = result.GetProperty("run");
        Assert.Equal("complete", run.GetProperty("status").GetString());
        var total = run.GetProperty("totals");
        Assert.True(total.GetProperty("completed").GetInt32() > 0);
        Assert.Equal(total.GetProperty("accepted").GetInt32(), total.GetProperty("completed").GetInt32());
        Assert.Equal(total.GetProperty("offered").GetInt32(),
            total.GetProperty("accepted").GetInt32() + total.GetProperty("rejected").GetInt32());
        Assert.Equal(0, total.GetProperty("failed").GetInt32());
        Assert.True(total.GetProperty("wait").GetProperty("p95").GetDouble() >= 0);
        Assert.True(total.GetProperty("priorityWait").GetProperty("p95").GetDouble() >= 0);
        var points = result.GetProperty("points").EnumerateArray().ToArray();
        Assert.True(points.Length >= 2);
        Assert.Equal(0, points[^1].GetProperty("depth").GetInt32());
        Assert.Equal(total.GetProperty("offered").GetInt32(),
            points.Sum(point => point.GetProperty("counts").GetProperty("offered").GetInt32()));
        if (overload)
        {
            Assert.True(total.GetProperty("rejected").GetInt32() > 0);
            Assert.Equal("exceeded", run.GetProperty("verdict").GetString());
            Assert.True(run.GetProperty("firstRejectionSeconds").GetDouble() > 0);
        }

        JsonElement dashboard;
        do
        {
            dashboard = await client.GetFromJsonAsync<JsonElement>("/dashboard/api", timeout.Token);
            if (dashboard.GetProperty("runtime").ValueKind == JsonValueKind.Object) break;
            await Task.Delay(100, timeout.Token);
        } while (true);
        Assert.Equal("demo", Assert.Single(dashboard.GetProperty("runtime").GetProperty("games").EnumerateArray()).GetProperty("id").GetString());
        Assert.All(dashboard.GetProperty("points").EnumerateArray(),
            point => Assert.Equal(0, point.GetProperty("gameCommands").GetInt32()));
        Assert.Single((await client.GetFromJsonAsync<JsonElement>(Runs, timeout.Token)).EnumerateArray());
    }

    [Fact]
    public async Task Rejects_Concurrent_And_Invalid_Runs_And_Stops_The_Active_Run()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var defaults = Defaults();
        await using var factory = WithLoadLab(defaults);
        using var client = Authorized(factory);
        using var anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new("https://localhost") });
        using var denied = await anonymous.GetAsync(Runs, timeout.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        anonymous.DefaultRequestHeaders.Authorization = client.DefaultRequestHeaders.Authorization;
        using var noHeader = await anonymous.PostAsJsonAsync(Runs, new { }, timeout.Token);
        Assert.Equal(HttpStatusCode.Forbidden, noHeader.StatusCode);

        using var detail = await client.GetAsync(Runs + "/" + Guid.Empty, timeout.Token);
        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
        using var unknown = await client.PostAsync(Runs + "/" + Guid.Empty + "/stop", null, timeout.Token);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        using var wrongType = await client.PostAsync(Runs, new StringContent("{}", Encoding.UTF8, "text/plain"), timeout.Token);
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, wrongType.StatusCode);
        using var invalid = await client.PostAsJsonAsync(Runs, new { rate = 99999, queue = "invalid" }, timeout.Token);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var broken = await client.PostAsync(Runs, new StringContent("{", Encoding.UTF8, "application/json"), timeout.Token);
        Assert.Equal(HttpStatusCode.BadRequest, broken.StatusCode);
        using var empty = await client.PostAsync(Runs, new StringContent("null", Encoding.UTF8, "application/json"), timeout.Token);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        using var large = await client.PostAsync(Runs, new StringContent(new string(' ', 4097), Encoding.UTF8, "application/json"), timeout.Token);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, large.StatusCode);

        using var first = await client.PostAsJsonAsync(Runs, new { durationSeconds = 15, rate = 100 }, timeout.Token);
        var uri = Assert.IsAssignableFrom<Uri>(first.Headers.Location).OriginalString;
        using var second = await client.PostAsJsonAsync(Runs, new { durationSeconds = 2 }, timeout.Token);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        using var noStopHeader = await anonymous.PostAsync(uri + "/stop", null, timeout.Token);
        Assert.Equal(HttpStatusCode.Forbidden, noStopHeader.StatusCode);
        using var stop = await client.PostAsync(uri + "/stop", null, timeout.Token);
        Assert.Equal(HttpStatusCode.OK, stop.StatusCode);
        var result = await WaitForStop(client, uri, timeout.Token);
        Assert.Equal("stopped", result.GetProperty("run").GetProperty("verdict").GetString());
        Assert.True(result.GetProperty("run").GetProperty("elapsedSeconds").GetDouble() < 15);
        using var repeat = await client.PostAsync(uri + "/stop", null, timeout.Token);
        Assert.Equal(HttpStatusCode.Conflict, repeat.StatusCode);
    }

    private static async Task<JsonElement> WaitForStop(HttpClient client, string uri, CancellationToken cancellation)
    {
        while (true)
        {
            var snapshot = await client.GetFromJsonAsync<JsonElement>(uri, cancellation);
            if (snapshot.GetProperty("run").GetProperty("verdict").ValueKind != JsonValueKind.Null) return snapshot;
            await Task.Delay(110, cancellation);
        }
    }

    private static ServerHostTests.ConfiguredFactory Defaults() =>
        new(Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json"));

    private static WebApplicationFactory<Program> WithLoadLab(WebApplicationFactory<Program> factory) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Dashboard:AccessKey"] = Key,
                ["Server:SnapshotOnStop"] = "false",
                ["Server:RestoreOnStart"] = "false"
            })));

    private static HttpClient Authorized(WebApplicationFactory<Program> factory)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new("https://localhost") });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"dashboard:{Key}")));
        client.DefaultRequestHeaders.Add("X-SpaceBattle-Lab", "1");
        return client;
    }
}
