using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class FleetOrdersHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.AddShared<IGameOrderModule, RegisterIoCDependencyFleetOrders>();
        services.TryAddShared<IProgramOrderMapper, FleetProgramOrderMapper>();
    }
}
