using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace SpaceBattle.PluginTests;

public sealed class DashboardApiBoundaryTests
{
    private const string Runs = "/dashboard/lab/runs";

    [Theory]
    [InlineData("127.0.0.1", HttpStatusCode.OK)]
    [InlineData("[::1]", HttpStatusCode.OK)]
    [InlineData("192.0.2.1", HttpStatusCode.Forbidden)]
    public async Task Dashboard_Allows_Only_Loopback_Addresses_In_The_Host_Header(string address, HttpStatusCode expected)
    {
        await using var host = LocalHostModulesHttpTests.DashboardHost();
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Host = address;

        using var response = await client.GetAsync("/dashboard/api");

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Dashboard_Applies_Time_Window_And_Only_Uses_Cursors_From_The_Current_Epoch()
    {
        await using var host = LocalHostModulesHttpTests.DashboardHost();
        using var client = host.CreateClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(50));
        JsonElement snapshot;
        do
        {
            snapshot = await client.GetFromJsonAsync<JsonElement>("/dashboard/api", timeout.Token);
        }
        while (snapshot.GetProperty("points").GetArrayLength() == 0 &&
               await timer.WaitForNextTickAsync(timeout.Token));

        var point = snapshot.GetProperty("points").EnumerateArray().First();
        var sequence = point.GetProperty("sequence").GetInt64();
        var capturedAt = point.GetProperty("at").GetInt64();
        var epoch = snapshot.GetProperty("epoch").GetString();
        var current = await client.GetFromJsonAsync<JsonElement>(
            $"/dashboard/api?epoch={epoch}&after={sequence}&until={capturedAt}", timeout.Token);
        var stale = await client.GetFromJsonAsync<JsonElement>(
            $"/dashboard/api?epoch=previous&after={sequence}&until={capturedAt}", timeout.Token);
        var earlier = await client.GetFromJsonAsync<JsonElement>(
            $"/dashboard/api?until={capturedAt - 1}", timeout.Token);

        Assert.Empty(current.GetProperty("points").EnumerateArray());
        Assert.Contains(stale.GetProperty("points").EnumerateArray(), entry => entry.GetProperty("sequence").GetInt64() == sequence);
        Assert.Empty(earlier.GetProperty("points").EnumerateArray());
    }

    [Fact]
    public async Task Invalid_Scenarios_Return_All_Field_Errors_And_Leave_History_Empty()
    {
        await using var host = LocalHostModulesHttpTests.DashboardHost();
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-SpaceBattle-Lab", "1");
        foreach (var upper in new[] { false, true })
        {
            var scenario = new
            {
                workload = "other", profile = "other", queue = "other",
                durationSeconds = upper ? 46 : 1, rate = upper ? 2001 : 19,
                workers = upper ? 5 : 0, capacity = upper ? 513 : 3,
                workMicroseconds = upper ? 1501 : -1, waitBudgetMs = upper ? 5001 : 0,
                rejectionBudgetPct = upper ? 101 : -1
            };
            using var reply = await client.PostAsJsonAsync(Runs, scenario);
            Assert.Equal(HttpStatusCode.BadRequest, reply.StatusCode);
            var problem = await reply.Content.ReadFromJsonAsync<JsonElement>();
            var keys = problem.GetProperty("errors").EnumerateObject().Select(property => property.Name);
            Assert.Equal(new[] { "Capacity", "DurationSeconds", "Profile", "Queue", "Rate", "RejectionBudgetPct",
                "WaitBudgetMs", "WorkMicroseconds", "Workers", "Workload" }, keys.Order(StringComparer.Ordinal));
        }
        var history = await client.GetFromJsonAsync<JsonElement>(Runs);
        Assert.Empty(history.EnumerateArray());
    }

    [Fact]
    public async Task Both_Fixed_Length_And_Streamed_Bodies_Respect_The_Lab_Byte_Limit()
    {
        await using var host = LocalHostModulesHttpTests.DashboardHost();
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-SpaceBattle-Lab", "1");
        foreach (var (body, media, status) in new[]
        {
            ("{}", "text/plain", HttpStatusCode.UnsupportedMediaType),
            ("{", "application/json", HttpStatusCode.BadRequest),
            ("null", "application/json", HttpStatusCode.BadRequest),
            (new string(' ', 4097), "application/json", HttpStatusCode.RequestEntityTooLarge)
        })
        {
            using var content = new StringContent(body, Encoding.UTF8, media);
            using var response = await client.PostAsync(Runs, content);
            Assert.Equal(status, response.StatusCode);
        }
        using var request = new HttpRequestMessage(HttpMethod.Post, Runs);
        request.Headers.TransferEncodingChunked = true;
        request.Content = new StringContent(new string(' ', 4097), Encoding.UTF8, "application/json");
        using var chunked = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, chunked.StatusCode);
    }

    [Fact]
    public async Task Stopping_A_Run_Releases_Admission_And_Preserves_The_Stopped_Result()
    {
        await using var host = LocalHostModulesHttpTests.DashboardHost();
        using var client = host.CreateClient();
        var unknown = Runs + "/" + Guid.NewGuid();
        using var unknownDetail = await client.GetAsync(unknown);
        Assert.Equal(HttpStatusCode.NotFound, unknownDetail.StatusCode);
        using var noPermission = await client.PostAsync(unknown + "/stop", null);
        Assert.Equal(HttpStatusCode.Forbidden, noPermission.StatusCode);
        client.DefaultRequestHeaders.Add("X-SpaceBattle-Lab", "1");
        using var noRun = await client.PostAsync(unknown + "/stop", null);
        Assert.Equal(HttpStatusCode.NotFound, noRun.StatusCode);

        var scenario = new { durationSeconds = 45, rate = 20, capacity = 4, workers = 1 };
        using var started = await client.PostAsJsonAsync(Runs, scenario);
        Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        var path = Assert.IsType<Uri>(started.Headers.Location).ToString();
        using var busy = await client.PostAsJsonAsync(Runs, scenario);
        Assert.Equal(HttpStatusCode.Conflict, busy.StatusCode);
        using var stopped = await client.PostAsync(path + "/stop", null);
        Assert.Equal(HttpStatusCode.OK, stopped.StatusCode);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        JsonElement run;
        do
        {
            var detail = await client.GetFromJsonAsync<JsonElement>(path, limit.Token);
            run = detail.GetProperty("run");
            if (run.GetProperty("verdict").ValueKind != JsonValueKind.Null) break;
            await Task.Delay(20, limit.Token);
        } while (true);
        Assert.Equal("stopped", run.GetProperty("verdict").GetString());
        using var duplicate = await client.PostAsync(path + "/stop", null);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        using var next = await client.PostAsJsonAsync(Runs, scenario);
        Assert.Equal(HttpStatusCode.Accepted, next.StatusCode);
    }

    [Fact]
    public async Task Dashboard_Requires_A_Matching_Basic_Key_And_Checks_The_Request_Host()
    {
        await using var host = LocalHostModulesHttpTests.DashboardHost("test-key");
        using var client = host.CreateClient();
        foreach (var header in new[] { "Bearer token", "Basic invalid!", "Basic " + Convert.ToBase64String("dashboard:wrong"u8) })
        {
            client.DefaultRequestHeaders.Remove("Authorization");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", header);
            using var denied = await client.GetAsync("/dashboard/api");
            Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);
            Assert.Equal("Basic", Assert.Single(denied.Headers.WwwAuthenticate).Scheme);
        }
        client.DefaultRequestHeaders.Authorization = new("Basic", Convert.ToBase64String("dashboard:test-key"u8));
        client.DefaultRequestHeaders.Host = "external.example";
        using var remote = await client.GetAsync("/dashboard/api");
        Assert.Equal(HttpStatusCode.Forbidden, remote.StatusCode);
        using var unconfigured = LocalHostModulesHttpTests.DashboardHost();
        using var external = unconfigured.CreateClient();
        external.DefaultRequestHeaders.Host = "external.example";
        using var forbidden = await external.GetAsync("/dashboard/api");
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        client.DefaultRequestHeaders.Host = "localhost";
        using var local = await client.GetAsync("/dashboard/api");
        Assert.Equal(HttpStatusCode.OK, local.StatusCode);
    }
}
