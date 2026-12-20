using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace SpaceBattle.PluginTests;

public sealed class DashboardLoadSelectionTests
{
    [Theory]
    [InlineData(null, "steady", "Workload")]
    [InlineData("Messages", "steady", "Workload")]
    [InlineData("messages", null, "Profile")]
    [InlineData("messages", "Ramp", "Profile")]
    public async Task Load_Lab_Rejects_Missing_And_Unknown_Strategies(string? workload, string? profile, string field)
    {
        await using var host = LocalHostModulesHttpTests.DashboardHost();
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-SpaceBattle-Lab", "1");

        using var response = await client.PostAsJsonAsync("/dashboard/lab/runs", new { workload, profile });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(field, Assert.Single(problem.GetProperty("errors").EnumerateObject()).Name);
    }
}
