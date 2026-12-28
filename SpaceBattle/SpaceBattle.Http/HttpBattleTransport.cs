using Platform.Runtime;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class HttpBattleTransport : IBattleComposition
{
    public PreparedBattle Prepare(IBattleBinding binding, string[] arguments, ResourceGroup resources, Action requestStop)
    {
        var builder = WebApplication.CreateBuilder(
            ["--applicationName", typeof(HttpApplication).Assembly.GetName().Name!, .. arguments]);
        var app = resources.Own(HttpApplication.Build(builder,
            services => services.AddShared<IExecutionRegistration>(binding).AddShared<IServerExtension>(binding)
                .AddShared(binding.Settings).AddShared(new BattleShutdown(requestStop)),
            services => services.Remove(services.Single(s => s.ImplementationType == typeof(ServerLifetime)))));
        var application = app.Services.GetRequiredService<IServerApplication>();
        return new PreparedBattle(application, app.Services.GetRequiredService<HttpGameServices>().Transfer,
            [new HttpBattleEndpoint(app)]);
    }
}
