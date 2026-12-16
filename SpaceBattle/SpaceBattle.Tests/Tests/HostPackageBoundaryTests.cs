using System.Net;
using Microsoft.AspNetCore.Hosting;
using SpaceBattle.Http;

namespace SpaceBattle.Tests;

public sealed class HostPackageBoundaryTests
{
    [Theory]
    [InlineData(true, HttpStatusCode.Unauthorized)]
    [InlineData(false, HttpStatusCode.NotFound)]
    public async Task Projection_Routes_Are_Optional_And_Messages_Stay_Protected(bool enabled, HttpStatusCode expected)
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            await using var standard = new ServerHostTests.ConfiguredFactory(path);
            await using var host = standard.WithWebHostBuilder(builder =>
                builder.UseSetting("Server:Modules:Projections", enabled.ToString()));
            using var client = host.CreateClient();
            foreach (var route in new[] { "state", "result" })
            {
                using var response = await client.GetAsync("/games/demo/" + route);
                Assert.Equal(expected, response.StatusCode);
            }
            using var rejected = await client.PostAsync("/messages", null);
            Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void The_Projection_Package_And_Host_Only_Share_Contracts()
    {
        var host = typeof(Program).Assembly;
        var contracts = typeof(IHttpHostModule).Assembly;
        Assert.NotSame(host, contracts);
        Assert.DoesNotContain(host.GetReferencedAssemblies(), reference => reference.Name == "GameProjectionHost");
        var plugin = System.Reflection.Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, "GameProjectionHost.dll"));
        Assert.DoesNotContain(plugin.GetReferencedAssemblies(), reference => reference.Name == host.GetName().Name);
        Assert.Contains(plugin.GetExportedTypes(), typeof(IHttpHostModule).IsAssignableFrom);
    }
}
