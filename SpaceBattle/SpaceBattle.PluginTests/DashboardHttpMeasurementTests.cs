using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;

namespace SpaceBattle.PluginTests;

public sealed class DashboardHttpMeasurementTests
{
    private const string Route = "/dashboard-test/response/{code:int}";

    [Fact]
    public async Task Dashboard_Counts_Http_Responses_By_Status_And_Excludes_Unmatched_Requests()
    {
        await using var host = LocalHostModulesHttpTests.DashboardHost(configure: services =>
            services.AddSingleton<IHttpRouteModule>(new StatusRoutes()));
        using var client = host.CreateClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        foreach (var code in new[] { 200, 304, 400, 500, 503 })
        {
            using var response = await client.GetAsync($"/dashboard-test/response/{code}", timeout.Token);
            Assert.Equal((HttpStatusCode)code, response.StatusCode);
        }
        using var missing = await client.GetAsync("/dashboard-test/unmatched", timeout.Token);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(50));
        do
        {
            var snapshot = await client.GetFromJsonAsync<JsonElement>("/dashboard/api", timeout.Token);
            var routes = snapshot.GetProperty("routes").EnumerateArray().Select(route => route.GetString()).ToArray();
            var index = Array.IndexOf(routes, $"GET {Route}");
            Assert.True(index >= 0);
            Assert.DoesNotContain("GET /dashboard-test/unmatched", routes);
            var intervals = snapshot.GetProperty("points").EnumerateArray()
                .Select(point => point.GetProperty("http")[index]).Where(interval => interval.ValueKind == JsonValueKind.Object)
                .ToArray();
            if (Count(intervals, "completed") < 5) continue;

            Assert.Equal(5, Count(intervals, "completed"));
            Assert.Equal(1, Count(intervals, "success"));
            Assert.Equal(1, Count(intervals, "clientErrors"));
            Assert.Equal(2, Count(intervals, "serverErrors"));
            Assert.Equal(1, Count(intervals, "unavailable"));
            return;
        }
        while (await timer.WaitForNextTickAsync(timeout.Token));
    }

    private static long Count(IEnumerable<JsonElement> intervals, string property) =>
        intervals.Sum(interval => interval.GetProperty(property).GetInt64());

    private sealed class StatusRoutes : IHttpRouteModule
    {
        public void Map(WebApplication app) => app.MapGet(Route, (int code) => Results.StatusCode(code));
    }
}
