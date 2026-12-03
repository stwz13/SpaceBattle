using App;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class HostModuleCompositionTests
{
    private const string GameId = "module-game";
    private const string ValueKey = "Tests.HostModule.Value";
    private const string Endpoint = "/host-module";

    [Fact]
    public async Task A_Registered_Module_Adds_A_Route_And_Game_Scope_Dependency()
    {
        var serverModule = new Mock<IServerExtension>(MockBehavior.Strict);
        serverModule.Setup(module => module.Configure(It.IsAny<ServerExtensionRegistration>()))
            .Callback<ServerExtensionRegistration>(registration =>
            {
                registration.AddOptions(options => options.Games = [GameId]);
                registration.AfterCommands(_ => Ioc.Resolve<App.ICommand>("IoC.Register", ValueKey,
                    (Func<object[], object>)(_ => "module-loaded")).Execute());
            });
        var routes = new Mock<IHttpRouteModule>(MockBehavior.Strict);
        routes.Setup(module => module.Map(It.IsAny<WebApplication>()))
            .Callback<WebApplication>(app => app.MapGet(Endpoint, ReadModuleValue));

        var snapshots = Path.Combine(Path.GetTempPath(), $"SpaceBattle-{Guid.NewGuid():N}.json");
        try
        {
            await using var standard = new ServerHostTests.ConfiguredFactory(snapshots);
            await using var host = standard.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(serverModule.Object);
                services.AddSingleton(routes.Object);
            }));
            using var client = host.CreateClient();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            Assert.Equal("module-loaded", await client.GetStringAsync(Endpoint, timeout.Token));
            serverModule.Verify(module => module.Configure(It.IsAny<ServerExtensionRegistration>()), Times.Once());
            routes.Verify(module => module.Map(It.IsAny<WebApplication>()), Times.Once());
        }
        finally { File.Delete(snapshots); }
    }

    private static async Task<string> ReadModuleValue(IServerApplication server, CancellationToken cancellationToken)
    {
        var game = (IManagedGameHost)server.Runtime.Find(GameId);
        var value = string.Empty;
        await game.Execute(() => value = Ioc.Resolve<string>(ValueKey)).WaitAsync(cancellationToken);
        return value;
    }
}
