using System.Net;
using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class MeteorFieldHttpTests
{
    private sealed class Factory(TimeProvider clock) : WebApplicationFactory<Program>
    {
        public Action<string>? ObservePhase { get; init; }
        public IGameRuntime Runtime => Services.GetRequiredService<IServerApplication>().Runtime;

        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.ConfigureServices(services =>
        {
            services.AddSingleton(clock);
            if (ObservePhase is { } observe)
                services.AddSingleton<IGameRuleParameter>(new GameClassParameter<int>("Tests.TickRule", value => value.GetInt32(), marker =>
                    RegisterIoCDependencyBattleTickRules.Add<ProbeRule, ProbeState>("Tests.TickRule",
                        (_, restored) => new ProbeRule(restored ?? new ProbeState(marker), observe), rule => rule.State)));
            services.AddSingleton<Func<MeteorFieldOptions?>>(() => new MeteorFieldOptions
            {
                LeftX = -4, RightX = 4, MinY = 0, MaxY = 1, MaxActive = 2,
            });
            services.AddSingleton(new ServerOptions
            {
                JwtSecret = AuthenticationTests.Secret,
                AllowedCommands = ["CreateItem"],
                CommandTargets = new() { ["CreateItem"] = "id" },
                Players = new[] { "p1", "p2" }.ToDictionary(player => player, _ =>
                    new PlayerAccessOptions { Commands = ["CreateItem"], Items = ["*"] }),
                ItemKinds = new() { ["Ship"] = ["Owner", "Position"] },
            });
        });
    }
}
