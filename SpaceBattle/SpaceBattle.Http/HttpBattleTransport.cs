using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class HttpBattleTransport : IBattleTransport
{
    public async Task<IBattleEndpoint> OpenAsync(IExecutionRegistration execution, IServerExtension module, string[] arguments)
    {
        var app = HttpApplication.Build(WebApplication.CreateBuilder(
            ["--applicationName", typeof(HttpApplication).Assembly.GetName().Name!, .. arguments]),
            services => services.AddShared(execution).AddShared(module));
        try
        {
            await app.StartAsync();
            return new HttpBattleEndpoint(app, app.Services.GetRequiredService<HttpGameServices>());
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }
}
