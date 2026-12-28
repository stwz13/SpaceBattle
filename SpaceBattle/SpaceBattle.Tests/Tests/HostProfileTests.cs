using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;

namespace SpaceBattle.Tests;

public sealed class HostProfileTests
{
    private const string Prefix = "Server:Profiles:probe:Modules:";

    [Theory]
    [InlineData("minimal", false, false)]
    [InlineData("demo", true, false)]
    [InlineData("full", true, true)]
    public void Selected_Profile_Registers_Only_Its_Routes(string name, bool lobby, bool transfer)
    {
        var config = new ConfigurationManager();
        config.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"));
        config["Server:Profile"] = name;
        var services = new ServiceCollection();
        FixtureComposition.Configure(services, config);
        var routes = services.Where(s => s.ServiceType == typeof(IHttpRouteModule))
            .Select(s => s.ImplementationType?.Assembly.GetName().Name).ToArray();
        Assert.Equal(lobby, routes.Contains("GameLobbyHost"));
        Assert.Equal(transfer, routes.Contains("PeerTransferHost"));
    }

    [Theory]
    [InlineData("Requires:0", "other", "Requires:0", "probe", "cycle")]
    [InlineData("Requires:0", "unknown", "Provides:0", "another", "Missing provider")]
    [InlineData("Provides:0", "duplicate", "Provides:0", "duplicate", "Conflicting")]
    public void Invalid_Graph_Rejects_Before_Registration(string first, string a, string second, string b, string reason)
    {
        var config = Configuration();
        config[Prefix + "probe:" + first] = a;
        config[Prefix + "other:" + second] = b;
        var services = new ServiceCollection();
        var error = Assert.Throws<FormatException>(() => FixtureComposition.Configure(services, config));
        Assert.Contains(reason, error.Message);
        Assert.Empty(services);
    }

    [Fact]
    public void Missing_And_Incompatible_Packages_Reject_Before_Startup()
    {
        var config = Configuration();
        config[Prefix + "unknown:Requires:0"] = "probe";
        Assert.Throws<FormatException>(() => FixtureComposition.Configure(new ServiceCollection(), config));
        config[Prefix + "unknown:Path"] = typeof(HostComposition).Assembly.Location;
        Assert.Throws<FormatException>(() => FixtureComposition.Configure(new ServiceCollection(), config));
    }

    [Fact]
    public void Failure_Restores_Services_And_Retry_Loads_Duplicate_Once()
    {
        var config = Configuration();
        config[Prefix + "probe:Provides:0"] = "feature";
        config[Prefix + "alias:Requires:0"] = "feature";
        config[Prefix + "alias:Path"] = typeof(Probe).Assembly.Location;
        var services = new ServiceCollection();
        var marker = new List<string>();
        services.AddSingleton(marker);
        config["Fail"] = "true";
        Assert.Throws<InvalidOperationException>(() => FixtureComposition.Configure(services, config));
        Assert.Single(services);
        Assert.Equal(["configure", "dispose"], marker);
        config["Fail"] = "false";
        FixtureComposition.Configure(services, config);
        Assert.Equal(["configure", "dispose", "configure"], marker);
    }

    private static ConfigurationManager Configuration() => new()
    {
        ["Server:Profile"] = "probe",
        [Prefix + "probe:Path"] = typeof(Probe).Assembly.Location
    };

    public sealed class Probe : IHttpServerLifecycleModule, IDisposable
    {
        private List<string>? _events;
        private bool _fail;

        public void Configure(IServiceCollection services, IConfiguration configuration)
        {
            _events = (List<string>)services.Single().ImplementationInstance!;
            _events.Add("configure");
            _fail = configuration.GetValue<bool>("Fail");
        }

        public void RegisterAfterServer(IServiceCollection services)
        {
            if (_fail) throw new InvalidOperationException();
        }

        public void Dispose() => _events?.Add("dispose");
    }
}
