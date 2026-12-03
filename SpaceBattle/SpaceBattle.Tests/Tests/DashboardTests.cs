using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public class DashboardTests
{
    [Fact]
    public async Task Dashboard_Requires_Its_Own_Credentials_And_Reports_HTTP_And_Game_Execution()
    {
        const string key = "dashboard-test-key";
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        await using var defaults = new ServerHostTests.ConfiguredFactory(path);
        await using var factory = defaults.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Dashboard:AccessKey"] = key,
                ["Server:SnapshotOnStop"] = "false",
                ["Server:InboxCapacity"] = "1"
            })));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new("https://localhost") });

        using var denied = await client.GetAsync("/dashboard/api", timeout.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
        using var malformed = new HttpRequestMessage(HttpMethod.Get, "/dashboard/style.css");
        malformed.Headers.Authorization = new AuthenticationHeaderValue("Basic", "!invalid");
        using var rejectedKey = await client.SendAsync(malformed, timeout.Token);
        Assert.Equal(HttpStatusCode.Unauthorized, rejectedKey.StatusCode);
        var credentials = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"dashboard:{key}")));
        using var dashboard = new HttpRequestMessage(HttpMethod.Get, "/dashboard/");
        dashboard.Headers.Authorization = credentials;
        using var page = await client.SendAsync(dashboard, timeout.Token);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal("text/html", page.Content.Headers.ContentType?.MediaType);

        using var rejected = await HttpApiTests.Post(client, "{}", null);
        Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
        using var languages = await client.GetAsync("/programs/languages", timeout.Token);
        Assert.Equal(HttpStatusCode.OK, languages.StatusCode);
        var runtime = factory.Services.GetRequiredService<ServerApplication>().Runtime;
        var game = (ManagedGameHost)runtime.Find("demo");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var blocked = game.Execute(() =>
        {
            entered.SetResult();
            release.Wait(timeout.Token);
        });
        try
        {
            await entered.Task.WaitAsync(timeout.Token);
            const string message = """{"gameId":"demo","command":"CreateItem","args":{"kind":"Ship","id":"s","properties":{"Fuel":{"type":"int","value":5},"Owner":{"type":"string","value":"p"}}}}""";
            var token = AuthenticationTests.Token("p", "demo");
            using var accepted = await HttpApiTests.Post(client, message, token);
            Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
            using var overload = await HttpApiTests.Post(client, message, token);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, overload.StatusCode);
            Assert.Equal(TimeSpan.FromSeconds(1), overload.Headers.RetryAfter?.Delta);
        }
        finally { release.Set(); }
        await blocked.WaitAsync(timeout.Token);
        await game.Enqueue(() => Thread.Sleep(30)).WaitAsync(timeout.Token);

        JsonElement snapshot;
        while (true)
        {
            snapshot = await ReadSnapshot(client, credentials, "/dashboard/api?minutes=1", timeout.Token);
            if (snapshot.GetProperty("points").EnumerateArray().Any(point => point.GetProperty("overruns").GetInt64() > 0))
                break;
            await Task.Delay(100, timeout.Token);
        }

        var points = snapshot.GetProperty("points").EnumerateArray().ToArray();
        var routes = snapshot.GetProperty("routes").EnumerateArray().Select(route => route.GetString()).ToArray();
        var messageRoute = Array.IndexOf(routes, "POST /messages");
        var languagesRoute = Array.IndexOf(routes, "GET /programs/languages");
        Assert.True(messageRoute >= 0);
        Assert.True(languagesRoute >= 0);
        Assert.DoesNotContain(routes, route => route?.Contains("/dashboard", StringComparison.Ordinal) == true);
        var http = Intervals(points, messageRoute).ToArray();
        Assert.Equal(1, http.Sum(interval => interval.GetProperty("success").GetInt64()));
        Assert.Equal(1, http.Sum(interval => interval.GetProperty("clientErrors").GetInt64()));
        Assert.Equal(1, http.Sum(interval => interval.GetProperty("serverErrors").GetInt64()));
        Assert.Equal(1, http.Sum(interval => interval.GetProperty("unavailable").GetInt64()));
        Assert.Equal(3, http.Sum(interval => interval.GetProperty("histogram").EnumerateArray().Sum(bucket => bucket.GetInt64())));
        Assert.Equal(1, Intervals(points, languagesRoute).Sum(interval => interval.GetProperty("success").GetInt64()));
        Assert.Equal(1, points.Sum(point => point.GetProperty("timedMessages").GetInt64()));
        Assert.True(points.Sum(point => point.GetProperty("gameCommands").GetInt64()) >= 2);
        var server = snapshot.GetProperty("runtime");
        Assert.Equal(3, server.GetProperty("workers").GetArrayLength());
        Assert.Equal(1, server.GetProperty("workers").EnumerateArray().Sum(worker => worker.GetProperty("rejected").GetInt64()));
        Assert.Equal("demo", server.GetProperty("games")[0].GetProperty("id").GetString());
        Assert.NotEqual(JsonValueKind.Null, server.GetProperty("games")[0].GetProperty("waitMs").ValueKind);

        var epoch = snapshot.GetProperty("epoch").GetString();
        var latest = points[^1];
        var sequence = latest.GetProperty("sequence").GetInt64();
        var at = latest.GetProperty("at").GetInt64();
        var delta = await ReadSnapshot(client, credentials, $"/dashboard/api?epoch={epoch}&after={sequence}&until={at}", timeout.Token);
        Assert.Empty(delta.GetProperty("points").EnumerateArray());
    }

    private static IEnumerable<JsonElement> Intervals(JsonElement[] points, int route) => points
        .Select(point => point.GetProperty("http")[route]).Where(interval => interval.ValueKind != JsonValueKind.Null);

    [Fact]
    public async Task Default_Dashboard_Redirects_Local_Requests_And_Rejects_NonLocal_Requests()
    {
        await using var defaults = new ServerHostTests.ConfiguredFactory(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json"));
        await using var factory = defaults.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Server:SnapshotOnStop"] = "false" })));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        var local = await factory.Server.SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Loopback;
            context.Request.Host = new HostString("127.0.0.1");
            context.Request.Path = "/dashboard";
        }, timeout.Token);
        Assert.Equal(StatusCodes.Status302Found, local.Response.StatusCode);
        Assert.Equal("/dashboard/", local.Response.Headers.Location.ToString());

        using var client = factory.CreateClient();
        using var remote = await client.GetAsync("/dashboard/api", timeout.Token);
        Assert.Equal(HttpStatusCode.Forbidden, remote.StatusCode);
    }

    [Fact]
    public async Task Disabled_Dashboard_Does_Not_Map_API()
    {
        await using var defaults = new ServerHostTests.ConfiguredFactory(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json"));
        await using var factory = defaults.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Dashboard:Enabled"] = "false",
                ["Server:SnapshotOnStop"] = "false"
            })));
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/dashboard/api");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static async Task<JsonElement> ReadSnapshot(HttpClient client, AuthenticationHeaderValue credentials, string path,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Authorization = credentials;
        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken),
            cancellationToken: cancellationToken);
        return document.RootElement.Clone();
    }
}
