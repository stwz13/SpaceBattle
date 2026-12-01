using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

[assembly: HostingStartup(typeof(SpaceBattle.Http.NamedErrorActionsHostingStartup))]

namespace SpaceBattle.Http;

public sealed class NamedErrorActionsHostingStartup : IHostingStartup
{
    public void Configure(IWebHostBuilder builder) => builder.ConfigureServices(services =>
    {
        services.TryAddSingleton(provider => provider.GetRequiredService<ServerOptions>().ModuleSettings
            ?.Read<NamedErrorOptions>("ErrorActions") ?? new NamedErrorOptions());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IServerExtension, NamedErrorActionModule>());
    });
}
