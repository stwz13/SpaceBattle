using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ModularOptionsTests
{
    [Fact]
    public void Grouped_settings_read_independent_sections()
    {
        var config = new ConfigurationManager
        {
            ["Workers:Threads"] = "4",
            ["Server:Threads:JwtSecret"] = "ignored",
            ["Server:Transfers:BufferCapacity"] = "5",
            ["Server:Scheduling:QuantumMilliseconds"] = "0",
            ["Server:Snapshots:SnapshotPath"] = "checkpoint",
            ["Workers:Replicas"] = "32",
            ["Server:World:Games:0"] = "new",
            ["Server:Authorization:AllowedCommands:0"] = "Read",
            ["Server:Jwt:Issuer"] = "custom",
            ["Server:Jwt:Secret"] = "sample",
            ["Server:Jwt:Audience"] = "old-client",
            ["Server:Probe:Limit"] = "7"
        };
        var options = Resolve(config);
        config["Server:Probe:Limit"] = "99";
        Assert.Equal(7, options.ModuleSettings!.Read<LimitOptions>("Probe")!.Limit);
        Assert.Null(typeof(BattleOptions).GetProperty("Threads"));
        Assert.Equal(5, options.Transfers.BufferCapacity);
        Assert.Equal(0, options.Scheduling.QuantumMilliseconds);
        Assert.Equal("checkpoint", options.Snapshots.SnapshotPath);
        Assert.Null(typeof(PlacementOptions).GetProperty("RingReplicas"));
        Assert.Equal("new", Assert.Single(options.World.Games));
        Assert.Equal("Read", Assert.Single(options.Authorization.AllowedCommands));
        Assert.Equal("custom", JwtOptions.Read(options).Issuer);
        Assert.Equal("sample", JwtOptions.Read(options).Secret);
        Assert.Equal("old-client", JwtOptions.Read(options).Audience);
    }

    [Fact]
    public void Module_validates_its_own_section_only_when_registered()
    {
        var config = new ConfigurationManager { ["Server:Probe:Limit"] = "0" };
        Assert.Equal(1024, Resolve(config).Transfers.BufferCapacity);
        Assert.Throws<ArgumentOutOfRangeException>(() => Resolve(config, new LimitModule()));
    }

    [Fact]
    public void Changes_by_an_extension_do_not_mutate_callers_collections()
    {
        var options = new BattleOptions
        {
            World =
            {
                Games = ["old"],
                ItemKinds = new() { ["probe"] = ["old"] },
                OptionalItemProperties = new() { ["probe"] = ["old"] }
            },
            Authorization =
            {
                Players = new(StringComparer.OrdinalIgnoreCase) { ["test"] = new() { Items = ["old"] } },
                CommandAccessRules = new() { ["Use"] = ["old"] }
            }
        };
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            TestServerComposition.Create(options, null, null, null, [new Mutation()]));
        Assert.Equal("old", options.World.Games[0]);
        Assert.Equal("old", options.Authorization.Players["TEST"].Items[0]);
        Assert.Equal("old", options.World.ItemKinds["probe"][0]);
        Assert.Equal("old", options.Authorization.CommandAccessRules["Use"][0]);
        Assert.Equal("old", options.World.OptionalItemProperties["probe"][0]);
    }

    private static BattleOptions Resolve(IConfiguration config, IBattleOptionsContributor? module = null)
    {
        var services = new ServiceCollection();
        if (module != null) services.AddSingleton(module);
        FixtureComposition.Configure(services, config);
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<BattleOptions>();
    }

    public sealed class LimitOptions { public int Limit { get; set; } }

    private sealed class LimitModule : IBattleOptionsContributor
    {
        public void Configure(BattleOptions profile, IBattleModuleSettings settings) =>
            ArgumentOutOfRangeException.ThrowIfLessThan(settings.Read<LimitOptions>("Probe")!.Limit, 1);
    }

    private sealed class Mutation : IBattleExtension
    {
        public void Configure(BattleExtensionRegistration registration) => registration.AddOptions(options =>
        {
            options.World.Games[0] = "changed";
            options.Authorization.Players["TEST"].Items[0] = "changed";
            options.World.ItemKinds["probe"][0] = "changed";
            options.Authorization.CommandAccessRules["Use"][0] = "changed";
            options.World.OptionalItemProperties["probe"][0] = "changed";
            options.Transfers.BufferCapacity = 0;
        });
    }
}
