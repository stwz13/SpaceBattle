using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

[assembly: HostingStartup(typeof(SpaceBattle.Http.MeteorsHostingStartup))]

namespace SpaceBattle.Http;

public sealed class MeteorsHostingStartup : IHostingStartup
{
    public void Configure(IWebHostBuilder builder) => builder.ConfigureServices((context, services) =>
    {
        services.TryAddSingleton<Func<MeteorFieldOptions?>>(_ =>
        {
            var options = context.Configuration.GetSection("Server:BattleMeteors").Get<MeteorFieldOptions>();
            return () => options;
        });
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameRuleParameter, MeteorRule>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IServerExtension, MeteorAccessExtension>());
    });
}
