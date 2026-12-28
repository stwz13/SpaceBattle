using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SpaceBattle.Http;

namespace SpaceBattle.Tests;

public sealed class HostPackageBoundaryTests
{
    [Theory]
    [InlineData("Projections", "/games/demo/state", "GET", HttpStatusCode.Unauthorized)]
    [InlineData("Projections", "/games/demo/result", "GET", HttpStatusCode.Unauthorized)]
    [InlineData("PeerTransfer", "/games/demo/transfer", "POST", HttpStatusCode.Unauthorized)]
    [InlineData("PeerTransfer", "/internal/game-transfers/messages", "POST", HttpStatusCode.Unauthorized)]
    [InlineData("Lobby", "/games/demo/rules/lobby", "POST", HttpStatusCode.Unauthorized)]
    [InlineData("Lobby", "/games/demo/rules", "GET", HttpStatusCode.Unauthorized)]
    [InlineData("Lobby", "/games/demo/rules/1/preview", "GET", HttpStatusCode.Unauthorized)]
    [InlineData("Lobby", "/games/demo/rules/live", "GET", HttpStatusCode.Unauthorized)]
    [InlineData("RuleLibrary", "/rule-library", "GET", HttpStatusCode.OK)]
    [InlineData("OrderFeedback", "/games/demo/orders/11111111-1111-1111-1111-111111111111", "GET", HttpStatusCode.Unauthorized)]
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Transfer_Cleanup_Is_Registered_Once_After_Server_Only_When_Enabled(bool enabled)
    {
        var config = new ConfigurationManager();
        config["Server:Modules:PeerTransfer"] = enabled.ToString();
        if (enabled) config["Server:HostPlugins:duplicate"] = typeof(PeerTransferHostModule).Assembly.Location;
        var services = new ServiceCollection();
        FixtureComposition.Configure(services, config);
        var hosted = services.Where(service => service.ServiceType == typeof(IHostedService))
            .Select(service => service.ImplementationType).ToList();
        var cleanup = hosted.Where(type => type?.Assembly == typeof(PeerTransferHostModule).Assembly);
        if (!enabled)
        {
            Assert.Empty(cleanup);
            return;
        }
        var serverIndex = hosted.IndexOf(typeof(ServerLifetime));
        Assert.True(serverIndex >= 0);
        Assert.True(hosted.IndexOf(Assert.Single(cleanup)) > serverIndex);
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

    [Fact]
    public void Disabled_Library_Provides_An_Empty_Catalog_And_Rejects_Unknown_Packages()
    {
        var config = new ConfigurationManager { ["Server:Modules:RuleLibrary"] = "false" };
        var services = new ServiceCollection();
        FixtureComposition.Configure(services, config);
        using var provider = services.BuildServiceProvider();
        var catalog = provider.GetRequiredService<SpaceBattle.Lib.IGamePluginCatalog>();
        Assert.Empty(catalog.Names);
        Assert.Throws<KeyNotFoundException>(() => catalog.Load("missing"));
    }

    [Theory]
    [InlineData("ServerStopHost")]
    [InlineData("OrderFeedbackHost")]
    [InlineData("RuleLibraryHost")]
    [InlineData("GameLobbyHost")]
    [InlineData("PeerTransferHost")]
    [InlineData("GameProjectionHost")]
    [InlineData("PlayerTokenHost")]
    [InlineData("PlayerProgramHost")]
    [InlineData("DockerProgramHost")]
    public void Packages_And_Host_Only_Share_Contracts(string package)
    {
        var host = typeof(HttpApplication).Assembly;
        var contracts = typeof(IHttpHostModule).Assembly;
        Assert.NotSame(host, contracts);
        Assert.DoesNotContain(host.GetReferencedAssemblies(), reference => reference.Name == package);
        var plugin = System.Reflection.Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, package + ".dll"));
        Assert.DoesNotContain(plugin.GetReferencedAssemblies(), reference => reference.Name == host.GetName().Name);
        Assert.Contains(plugin.GetExportedTypes(), typeof(IHttpHostModule).IsAssignableFrom);
    }
}
