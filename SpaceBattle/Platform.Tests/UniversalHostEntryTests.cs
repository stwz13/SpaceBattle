using System.Security.Cryptography;
using Adapters.Execution;
using TicketsFixture;
using Platform.Contracts;
using Platform.Loader;

namespace Platform.Tests;

[CollectionDefinition("Host process state", DisableParallelization = true)]
public sealed class HostProcessCollection;

[Collection("Host process state")]
public sealed class UniversalHostEntryTests : IDisposable
{
    private readonly string _profile;

    public UniversalHostEntryTests()
    {
        var assembly = typeof(Tickets).Assembly;
        var name = assembly.GetName();
        var pin = new PackageIdentity(name.Name!, name.Version!.ToString(),
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(assembly.Location))));
        _profile = Path.Combine(Path.GetDirectoryName(assembly.Location)!, $"{Guid.NewGuid()}.json");
        File.WriteAllText(_profile, Wire.Write(new Installation(pin, "tenant", "instance", new Owner("a", 1))));
    }

    public void Dispose() => File.Delete(_profile);

    private static async Task<string> Run(string input, params string[] args)
    {
        Func<string[], Task> entry = HostCommand.ExecuteAsync;
        var previousIn = Console.In;
        var previousOut = Console.Out;
        using var reader = new StringReader(input);
        using var writer = new StringWriter();
        try
        {
            Console.SetIn(reader);
            Console.SetOut(writer);
            await Task.Run(() => entry(args)).WaitAsync(TimeSpan.FromSeconds(30));
            return writer.ToString();
        }
        finally
        {
            Console.SetIn(previousIn);
            Console.SetOut(previousOut);
        }
    }

    [Fact]
    public async Task Independent_packages_use_the_same_pinned_interface()
    {
        static PackageIdentity Pin(Type type)
        {
            var name = type.Assembly.GetName();
            return new(name.Name!, name.Version!.ToString(),
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(type.Assembly.Location))));
        }
        var contract = Pin(typeof(Greeting.Contracts.IGreeting));
        var profile = new Installation(Pin(typeof(GreetingConsumer.Consumer)), "t", "one", new Owner("a", 1),
            Packages: [Pin(typeof(GreetingProvider.Provider))]) { Contracts = [contract] };
        File.WriteAllText(_profile, Wire.Write(profile));
        Assert.Equal("Hello", (await Run("", "--serve", _profile)).Trim());
        Assert.NotEqual((profile with { Contracts = [] }).Fingerprint(), profile.Fingerprint());

        void Reject(params PackageIdentity[] pins) => Assert.Throws<InvalidDataException>(() =>
            InstallationPackages.Open(_profile, profile with { Contracts = pins }));
        Reject(contract, contract);
        Reject([null!]);
        Reject(contract with { Id = "" });
        Reject(contract with { Id = "../renamed" });
        Reject(contract with { Sha256 = "bad" });
        Reject(contract with { Version = "2.0.0.0" });
        Reject(contract with { Id = "Greeting.Provider" }, contract with { Id = "greeting.provider" });
        Reject(Pin(typeof(IApplicationModule)));

        using var combined = InstallationPackages.Open(_profile, profile with {
            Application = Pin(typeof(LedgerFixture.Ledger)),
            Packages = [Pin(typeof(LedgerPolicyProbe.BranchPolicy))]
        });
        Assert.Equal("ledger", combined.ApplicationId);
        using var catalog = new ContractCatalog();
        catalog.Add(typeof(Greeting.Contracts.IGreeting).Assembly.Location, contract);
        using var wrong = new ContractCatalog();
        Assert.Throws<InvalidDataException>(() => wrong.Add(typeof(Greeting.Contracts.IGreeting).Assembly.Location,
            contract with { Id = "Renamed" }));
        var name = typeof(Greeting.Contracts.IGreeting).Assembly.GetName();
        Assert.NotSame(typeof(Greeting.Contracts.IGreeting).Assembly, catalog.Resolve(name));
        name.Version = new Version(99, 0);
        Assert.Throws<InvalidDataException>(() => catalog.Resolve(name));
    }

    [Fact]
    public async Task Serve_activates_the_selected_module_and_releases_its_process_scope()
    {
        var assembly = typeof(HostedProbe.Probe).Assembly;
        var pin = new PackageIdentity(assembly.GetName().Name!, assembly.GetName().Version!.ToString(),
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(assembly.Location))));
        var profile = new Installation(pin, "tenant", "instance", new Owner("a", 1));
        File.WriteAllText(_profile, Wire.Write(profile));
        var output = await Run("", "--serve", _profile, "--urls", "loopback");
        Assert.Equal(new[] { "--urls|loopback", "released" }, output.Split(Environment.NewLine,
            StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public async Task Shared_profile_loads_addressed_package_and_dispatches_without_a_journal()
    {
        var assembly = typeof(HostedProbe.Probe).Assembly;
        var pin = new PackageIdentity(assembly.GetName().Name!, assembly.GetName().Version!.ToString(),
            Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(assembly.Location))));
        File.WriteAllText(_profile, Wire.Write(new Installation(pin, "tenant", "instance", new Owner("a", 1))));
        var manifest = _profile + ".shared";
        try
        {
            File.WriteAllText(manifest, Wire.Write(new SharedProfile(new() { ["probe"] = Path.GetFileName(_profile) })));
            var request = new Request(Guid.NewGuid(), "ping", "payload");
            var input = string.Join(Environment.NewLine,
                Wire.Write(new SharedRequest("probe", "invoke", request)),
                Wire.Write(new SharedRequest("probe", "save", Path: "unused")),
                Wire.Write(new SharedRequest("probe", "transfer", Destination: "unused", Id: Guid.NewGuid())));
            var output = await Run(input,
                "--shared", manifest, ".", "operator");
            Assert.Contains(Wire.Write(new Reply(request.Id, 1, "payload")), output);
            Assert.Equal(2, output.Split(nameof(NotSupportedException)).Length - 1);
            Assert.Contains("released", output);
        }
        finally { File.Delete(manifest); }
    }

    [Fact]
    public async Task Serve_without_a_server_provider_or_profile_is_rejected()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Run("", "--serve", _profile));
        await Assert.ThrowsAsync<ArgumentException>(() => Run("", "--serve"));
    }

    [Fact]
    public async Task Missing_subject_rejects_the_command_before_opening_a_store()
    {
        var error = await Assert.ThrowsAsync<ArgumentException>(() => Run("", _profile, "."));
        Assert.Contains("subject", error.Message);
    }

    [Theory]
    [InlineData("http://registry.example/")]
    [InlineData("ftp://127.0.0.1/")]
    public async Task Insecure_registry_is_rejected_before_credentials_are_used(string address)
    {
        var error = await Assert.ThrowsAsync<ArgumentException>(() => Run("", _profile, address, "operator", "assemblies"));
        Assert.Contains("HTTPS", error.Message);
    }

    [Theory]
    [InlineData("http://127.0.0.1/")]
    [InlineData("https://registry.example/")]
    public async Task Allowed_registry_requires_a_node_credential(string address)
    {
        const string key = "REGISTRY_TOKEN";
        var previous = Environment.GetEnvironmentVariable(key);
        try
        {
            Environment.SetEnvironmentVariable(key, null);
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                Run("", _profile, address, "operator", "assemblies"));
            Assert.Contains("credential", error.Message);
            Environment.SetEnvironmentVariable(key, "test-node");
            var output = await Run("", _profile, address, "operator", "assemblies");
            Assert.Contains("TicketsFixture", Wire.Read<string[]>(output));
        }
        finally { Environment.SetEnvironmentVariable(key, previous); }
    }

    [Fact]
    public async Task Relative_store_serves_the_next_query_after_malformed_input_and_stops_at_eof()
    {
        var directory = $"test-store-{Guid.NewGuid():N}";
        var query = new Request(Guid.NewGuid(), "List", "{}");
        try
        {
            var output = await Run("invalid\n" + Wire.Write(query) + "\n", _profile, directory, "alice");
            Assert.True(Directory.Exists(directory));
            var replies = output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Select(Wire.Read<Reply>);
            Assert.Collection(replies,
                invalid => Assert.Equal(Failure.InvalidInput, invalid.Error),
                result => Assert.Equal(new Reply(query.Id, 0, "[]"), result));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }
}
