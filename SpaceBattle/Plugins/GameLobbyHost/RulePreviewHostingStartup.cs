using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.Hosting;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class RulePreviewHostingStartup : IHostingStartup, IHttpHostModule
{
    public void Configure(IWebHostBuilder builder) => builder.ConfigureServices((context, services) =>
        Configure(services, context.Configuration));

    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddShared<IGameRulePreviewReader>(provider =>
            new GameRulePreviewReader(provider.GetRequiredService<GameRuleLibrary>().Prepare));
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, RulePreviewEndpoints>());
    }
}
