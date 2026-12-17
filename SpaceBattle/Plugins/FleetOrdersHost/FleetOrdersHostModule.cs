using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class FleetOrdersHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.AddShared<IGameOrderModule>(provider => new RegisterIoCDependencyFleetOrders(
            provider.GetServices<IGameContextOrder>().Concat(provider.GetServices<FleetContextOrder>()),
            provider.GetServices<IGameAccessRules>()));
        services.TryAddShared<IProgramOrderMapper, FleetProgramOrderMapper>();
    }
}
