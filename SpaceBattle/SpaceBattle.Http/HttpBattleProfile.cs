using Platform.Runtime;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class HttpBattleProfile : IBattleProfile
{
    public BattleSetup Prepare(IBattleBinding binding, string[] arguments, ResourceGroup resources)
    {
        var builder = WebApplication.CreateBuilder(
            ["--applicationName", typeof(HttpApplication).Assembly.GetName().Name!, .. arguments]);
        var services = builder.Services;
        services.AddShared<IExecutionRegistration>(binding).AddShared<IBattleExtension>(binding)
            .AddShared(binding.Settings);
        var endpoint = new HttpBattleEndpoint();
        HostComposition.Configure(services, builder.Configuration, endpoint.Register);
        var web = resources.Own(builder.Build());
        return ServerHostComposition.Read(web.Services) with
        {
            Transfer = (id, destination) => web.Services.GetRequiredService<HttpGameServices>().Transfer(id, destination),
            Connect = application => [endpoint.Bind(web, application)]
        };
    }
}
