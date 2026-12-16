using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.ObjectPool;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins.ObjectPooling;

public sealed class ObjectPoolHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        var capacity = configuration.GetValue("Server:ObjectPool:MaximumRetained", 64);
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);

        services.AddShared<IServerExtension>(provider =>
            new ObjectPoolExtension(provider.GetKeyedService<ObjectPoolProvider>(typeof(GameItemPool))
                ?? new DefaultObjectPoolProvider { MaximumRetained = capacity }));
    }
}
