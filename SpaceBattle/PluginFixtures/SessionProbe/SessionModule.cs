using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.PluginFixtures;

// Test-only provider for a single isolated process. Never included in a server profile by default.
public sealed class SessionModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        var token = configuration["Probe:Token"];
        var game = configuration["Probe:Game"];
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        ArgumentException.ThrowIfNullOrWhiteSpace(game);
        services.AddShared<IServerExtension>(new ProbeSession(token, game));
    }
}
