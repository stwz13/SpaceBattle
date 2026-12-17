using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ModularOptionsTests
{
    [Fact]
    public void Grouped_settings_override_flat_values_without_appending_collections()
    {
        var config = new ConfigurationManager
        {
            ["Server:ThreadCount"] = "2",
            ["Server:Threads:ThreadCount"] = "4",
            ["Server:Threads:JwtSecret"] = "ignored",
            ["Server:InboxCapacity"] = "1024",
            ["Server:Queues:InboxCapacity"] = "5",
            ["Server:Scheduling:QuantumMilliseconds"] = "0",
            ["Server:Snapshots:SnapshotPath"] = "checkpoint",
            ["Server:Placement:RingReplicas"] = "32",
            ["Server:Games:0"] = "old",
            ["Server:World:Games:0"] = "new",
            ["Server:Authorization:AllowedCommands:0"] = "Read",
            ["Server:Jwt:Issuer"] = "custom",
            ["Server:Jwt:Secret"] = "sample",
            ["Server:JwtAudience"] = "old-client",
            ["Server:Probe:Limit"] = "7"
        };
        var options = Resolve(config);
        config["Server:Probe:Limit"] = "99";
        Assert.Equal(7, options.ModuleSettings!.Read<LimitOptions>("Probe")!.Limit);
        Assert.Equal(4, options.ThreadCount);
        Assert.Equal(5, options.InboxCapacity);
        Assert.Equal(0, options.QuantumMilliseconds);
        Assert.Equal("checkpoint", options.SnapshotPath);
        Assert.Equal(32, options.RingReplicas);
        Assert.Equal("new", Assert.Single(options.Games));
        Assert.Equal("Read", Assert.Single(options.AllowedCommands));
        Assert.Equal("custom", options.JwtIssuer);
        Assert.Equal("sample", options.JwtSecret);
        Assert.Equal("old-client", options.JwtAudience);
    }

    [Fact]
    public void Module_validates_its_own_section_only_when_registered()
    {
        var config = new ConfigurationManager { ["Server:Probe:Limit"] = "0" };
        Assert.Equal(2, Resolve(config).Threads.ThreadCount);
        Assert.Throws<ArgumentOutOfRangeException>(() => Resolve(config, new LimitModule()));
    }

    [Fact]
    public void Changes_by_an_extension_do_not_mutate_callers_collections()
    {
        var options = new ServerOptions
        {
            Games = ["old"],
            Players = new(StringComparer.OrdinalIgnoreCase) { ["test"] = new() { Items = ["old"] } },
            ItemKinds = new() { ["probe"] = ["old"] },
            CommandAccessRules = new() { ["Use"] = ["old"] },
            OptionalItemProperties = new() { ["probe"] = ["old"] }
        };
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ServerComposition.Create(options, null, null, null, [new Mutation()]));
        Assert.Equal("old", options.Games[0]);
        Assert.Equal("old", options.Players["TEST"].Items[0]);
        Assert.Equal("old", options.ItemKinds["probe"][0]);
        Assert.Equal("old", options.CommandAccessRules["Use"][0]);
        Assert.Equal("old", options.OptionalItemProperties["probe"][0]);
    }

    private static ServerOptions Resolve(IConfiguration config, IServerOptionsContributor? module = null)
    {
        var services = new ServiceCollection();
        if (module != null) services.AddSingleton(module);
        HostComposition.Configure(services, config);
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<ServerOptions>();
    }

    public sealed class LimitOptions { public int Limit { get; set; } }

    private sealed class LimitModule : IServerOptionsContributor
    {
        public void Configure(ServerOptions profile, IServerModuleSettings settings) =>
            ArgumentOutOfRangeException.ThrowIfLessThan(settings.Read<LimitOptions>("Probe")!.Limit, 1);
    }

    private sealed class Mutation : IServerExtension
    {
        public void Configure(ServerExtensionRegistration registration) => registration.AddOptions(options =>
        {
            options.Games[0] = "changed";
            options.Players["TEST"].Items[0] = "changed";
            options.ItemKinds["probe"][0] = "changed";
            options.CommandAccessRules["Use"][0] = "changed";
            options.OptionalItemProperties["probe"][0] = "changed";
            options.ThreadCount = 0;
        });
    }
}
