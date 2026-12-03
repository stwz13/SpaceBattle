using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class ServerHostComposition
{
    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(provider => CreateApplication(provider, configuration));
        services.TryAddSingleton<IServerApplication>(provider => provider.GetRequiredService<ServerApplication>());
        services.TryAddSingleton<IReadOnlyDictionary<string, IRemoteServer>>(_ => new Dictionary<string, IRemoteServer>());
        services.TryAddSingleton(provider =>
        {
            var application = provider.GetRequiredService<IServerApplication>();
            var targets = provider.GetRequiredService<IReadOnlyDictionary<string, IRemoteServer>>();
            return new HttpGameServices(application.Tokens, application.Receiver,
                (id, destination) => targets.TryGetValue(destination, out var target)
                    ? application.Runtime.Transfer(id, target) : throw new KeyNotFoundException("Unknown destination."));
        });
        services.AddHostedService<ServerLifetime>();
    }

    private static ServerApplication CreateApplication(IServiceProvider services, IConfiguration configuration)
    {
        var options = services.GetRequiredService<ServerOptions>();
        var pluginPaths = configuration.GetSection("Server:CommandPlugins").Get<string[]>() ?? [];
        var plugins = CommandPluginLoader.Load(pluginPaths, options);
        return ServerComposition.Create(options,
            snapshots: services.GetService<ISnapshotStore>(),
            configureCommands: () =>
            {
                GameRuleComposition.Install(services);
                new RegisterIoCDependencyCommandPlugins(plugins, options.CommandTargets).Execute();
            },
            log: new ApplicationLog(services.GetRequiredService<ILogger<ApplicationLog>>()),
            modules: services.GetServices<IServerExtension>(),
            input: services.GetRequiredService<IGameInputFacade>(),
            snapshotWriter: services.GetService<IGameSnapshotFormatWriter>());
    }
}
