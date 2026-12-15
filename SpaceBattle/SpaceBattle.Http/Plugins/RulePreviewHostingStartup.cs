using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

[assembly: HostingStartup(typeof(SpaceBattle.Http.RulePreviewHostingStartup))]

namespace SpaceBattle.Http;

public sealed class RulePreviewHostingStartup : IHostingStartup
{
    public void Configure(IWebHostBuilder builder) => builder.ConfigureServices(services =>
    {
        services.TryAddShared<IGameRulePreviewReader>(provider =>
            new GameRulePreviewReader(provider.GetRequiredService<GameRuleLibrary>().Prepare));
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, RulePreviewEndpoints>());
    });
}
