using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class ServerExtensionHttpTests
{
    private sealed class Factory(bool withoutLimits = false) : WebApplicationFactory<Program>
    {
        public ProbeExtension Extension { get; } = new();
        public IGameRuntime Runtime => Services.GetRequiredService<IServerApplication>().Runtime;
        public IManagedGameHost Host => Assert.IsAssignableFrom<IManagedGameHost>(Runtime.Find(Match));

        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.ConfigureServices(services =>
        {
            if (withoutLimits)
                services.AddSingleton<Func<BattleLimits?>>(() => null);
            services.AddSingleton<IServerExtension>(Extension);
            services.AddSingleton<IHttpRouteModule, ProbeHttp>();
            services.AddSingleton<IHttpMessageSubmission, ProbeHttp>();
            services.AddSingleton<IHttpProgramSubmission, ProbeHttp>();
            services.AddSingleton<IHttpBattleResultReader, ProbeHttp>();
            services.AddSingleton<IGameRuleParameter>(new GameClassParameter<int>("Tests.TickProbe", value => value.GetInt32(), marker =>
                RegisterIoCDependencyBattleTickRules.Add<ProbeTick, ProbeState>("Tests.TickProbe", (_, restored) =>
                {
                    Extension.RestoredMarker = restored?.Marker;
                    return new ProbeTick(restored?.Marker ?? marker, Extension.ObservePhase);
                }, rule => new ProbeState(rule.Marker))));
            services.AddSingleton(new ServerOptions
            {
                JwtSecret = AuthenticationTests.Secret,
                AllowedCommands = ["CreateItem"],
                CommandTargets = new() { ["CreateItem"] = "id" },
                Players = new[] { "p1", "p2" }.ToDictionary(player => player, _ =>
                    new PlayerAccessOptions { Commands = ["CreateItem"], Items = ["*"] }),
                ItemKinds = new() { ["Ship"] = ["Owner", "Position"] },
                OptionalItemProperties = new() { ["Ship"] = ["Speed", "AbsentProperty", "Position"] }
            });
        });
    }
}
