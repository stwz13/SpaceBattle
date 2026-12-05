using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace SpaceBattle.Tests;

internal static class LegacyRuleTestConfiguration
{
    internal static IWebHostBuilder AllowLegacyRules(this IWebHostBuilder builder) =>
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["GameRules:AllowLegacyActions"] = "true" }));
}
