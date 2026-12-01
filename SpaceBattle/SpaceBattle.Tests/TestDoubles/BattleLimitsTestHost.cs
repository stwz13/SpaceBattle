using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class BattleLimitsTestHost(TimeProvider clock, bool withoutLimits = false) : WebApplicationFactory<Program>
{
    public IGameRuntime Runtime => Services.GetRequiredService<IServerApplication>().Runtime;
    public IManagedGameHost Game(string id) => Assert.IsAssignableFrom<IManagedGameHost>(Runtime.Find(id));

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.ConfigureServices((context, services) =>
    {
        services.AddSingleton(clock);
        if (withoutLimits)
            services.AddSingleton<Func<BattleLimits?>>(() => null);
        var options = context.Configuration.GetSection("Server").Get<ServerOptions>()!;
        options.Games = [];
        options.JwtSecret = AuthenticationTests.Secret;
        options.SnapshotOnStop = false;
        options.RestoreOnStart = false;
        services.AddSingleton(options);
    });
}
