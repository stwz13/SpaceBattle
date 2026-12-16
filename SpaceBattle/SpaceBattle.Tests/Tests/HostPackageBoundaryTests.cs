using System.Net;
using Microsoft.AspNetCore.Hosting;
using SpaceBattle.Http;

namespace SpaceBattle.Tests;

public sealed class HostPackageBoundaryTests
{
    [Theory]
    [InlineData("Projections", "/games/demo/state", "GET", HttpStatusCode.Unauthorized)]
    [InlineData("Projections", "/games/demo/result", "GET", HttpStatusCode.Unauthorized)]
    [InlineData("PlayerTokens", "/auth/player-token", "POST", HttpStatusCode.BadRequest)]
    [InlineData("PlayerPrograms", "/programs/languages", "GET", HttpStatusCode.OK)]
    public async Task Routes_Are_Optional_And_Messages_Stay_Protected(
        string module, string route, string method, HttpStatusCode expected)
    {
        foreach (var enabled in new[] { true, false })
            await VerifyRoute(module, route, method, enabled, enabled ? expected : HttpStatusCode.NotFound);
    }

    private static async Task VerifyRoute(string module, string route, string method, bool enabled, HttpStatusCode expected)
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            await using var standard = new ServerHostTests.ConfiguredFactory(path);
            await using var host = standard.WithWebHostBuilder(builder =>
                builder.UseSetting("Server:Modules:" + module, enabled.ToString()));
            using var client = host.CreateClient();
            using var request = new HttpRequestMessage(new HttpMethod(method), route);
            using var response = await client.SendAsync(request);
            Assert.Equal(expected, response.StatusCode);
            using var rejected = await client.PostAsync("/messages", null);
            Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task Program_Api_Without_Docker_Still_Lists_Languages()
    {
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            await using var standard = new ServerHostTests.ConfiguredFactory(path);
            await using var host = standard.WithWebHostBuilder(builder => builder.UseSetting("Server:Modules:Docker", "false"));
            using var client = host.CreateClient();
            Assert.Equal("[]", await client.GetStringAsync("/programs/languages"));
            Assert.Null(host.Services.GetService(typeof(IPlayerProgramSandbox)));
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("GameProjectionHost")]
    [InlineData("PlayerTokenHost")]
    [InlineData("PlayerProgramHost")]
    [InlineData("DockerProgramHost")]
    public void Packages_And_Host_Only_Share_Contracts(string package)
    {
        var host = typeof(Program).Assembly;
        var contracts = typeof(IHttpHostModule).Assembly;
        Assert.NotSame(host, contracts);
        Assert.DoesNotContain(host.GetReferencedAssemblies(), reference => reference.Name == package);
        var plugin = System.Reflection.Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, package + ".dll"));
        Assert.DoesNotContain(plugin.GetReferencedAssemblies(), reference => reference.Name == host.GetName().Name);
        Assert.Contains(plugin.GetExportedTypes(), typeof(IHttpHostModule).IsAssignableFrom);
    }
}
