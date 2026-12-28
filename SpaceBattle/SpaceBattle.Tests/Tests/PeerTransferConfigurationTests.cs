using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class PeerTransferConfigurationTests
{
    [Theory]
    [InlineData("SharedKey", "")]
    [InlineData("SharedKey", "too-short")]
    [InlineData("SharedKey", "peer-transfer-test-key-0000000000!00000")]
    [InlineData("Peers:target", "example.test")]
    [InlineData("Peers:target", "http://example.test")]
    [InlineData("Peers:target", "https://user@example.test")]
    [InlineData("Peers:target", "https://example.test/api")]
    [InlineData("Peers:target", "https://example.test/?x=1")]
    [InlineData("Peers:target", "https://example.test/#other")]
    [InlineData("RequestTimeout", "00:00:00")]
    [InlineData("RetryDelay", "00:00:00")]
    [InlineData("PreparedLifetime", "00:00:10")]
    public void Invalid_Peer_Configuration_Is_Rejected_Before_Resolving_Remotes(string setting, string value)
    {
        using var provider = Configure(setting, value);

        var error = Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<IReadOnlyDictionary<string, IRemoteServer>>());

        Assert.Single(error.Failures);
    }

    [Fact]
    public void Local_Development_Can_Register_A_Loopback_Http_Peer()
    {
        using var provider = Configure("Peers:target", "http://127.0.0.1:8080");

        Assert.Equal("target", Assert.Single(provider.GetRequiredService<IReadOnlyDictionary<string, IRemoteServer>>()).Key);
    }

    private static ServiceProvider Configure(string setting, string value)
    {
        var settings = new Dictionary<string, string?>
        {
            ["ServerTransfer:SharedKey"] = "peer-transfer-configuration-test-key",
            ["ServerTransfer:Peers:target"] = "https://example.test"
        };
        settings["ServerTransfer:" + setting] = value;
        var services = new ServiceCollection();
        services.AddLogging();
        FixtureComposition.Configure(services, new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        return services.BuildServiceProvider();
    }
}
