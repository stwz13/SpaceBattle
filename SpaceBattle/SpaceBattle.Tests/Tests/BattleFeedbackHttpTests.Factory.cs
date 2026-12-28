using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class BattleFeedbackHttpTests
{
    private sealed class Factory : WebApplicationFactory<HttpFixture>
    {
        public Action<IServiceCollection>? RegisterErrorActions { get; init; }
        public IBattleResultStore? Archive { get; init; }
        public Action<IServiceCollection>? RegisterProjections { get; init; }
        public IOrderFailureClassifier[] Classifiers { get; init; } = [];
        public bool EnableReceipts { get; init; } = true;

        protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.WithLongRunningBattle().ConfigureServices((context, services) =>
        {
            if (EnableReceipts)
                services.AddShared(new OrderReceiptOptions { Capacity = 32, Retention = TimeSpan.FromMinutes(1) });
            if (Archive is not null)
            {
                services.AddShared(Archive);
                new BattlePresentationHostModule().Configure(services, context.Configuration);
            }
            services.AddShared<IPlayerProgramLanguage, TestLanguage>();
            RegisterProjections?.Invoke(services);
            foreach (var classifier in Classifiers) services.AddShared(classifier);
            services.AddShared(new ServerOptions
            {
                ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings(),
                Authorization =
                {
                    AllowedCommands = ["CreateItem", FleetOrderCommand.Name],
                    CommandTargets = new() { ["CreateItem"] = "id", [FleetOrderCommand.Name] = "id" },
                    Players = new[] { "p1", "p2" }.ToDictionary(player => player, _ =>
                    new PlayerAccessOptions { Commands = ["CreateItem", FleetOrderCommand.Name], Items = ["*"] })
                }
            });
            RegisterErrorActions?.Invoke(services);
        });
    }
}
