using System.Reflection;
using System.Security.Cryptography;
using Adapters.Execution;
using Applications.Tickets;
using Platform.Loader;
using Platform.Runtime;

namespace Platform.Tests;

public sealed class InstallationTests
{
    private static PackageIdentity Pin(Assembly assembly) => new(assembly.GetName().Name!,
        assembly.GetName().Version!.ToString(), Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(assembly.Location))));

    private static string PathFor(Assembly assembly) => Path.Combine(Path.GetDirectoryName(assembly.Location)!, "installation.json");

    [Fact]
    public void Profile_loads_all_ordered_packages_and_preserves_legacy_fingerprint()
    {
        var app = typeof(Tickets).Assembly;
        var pin = Pin(app);
        var extension = Pin(typeof(Adapters.Extensions.XmlModule).Assembly);
        var extra = Pin(typeof(EchoModule.Echo).Assembly);
        var legacy = new Installation(pin, "tenant", "instance", new Owner("a", 1), extension);
        Assert.Equal(Wire.Hash(new { Application = pin, Extensions = extension }), legacy.Fingerprint());
        Assert.Equal(legacy, Wire.Read<Installation>(Wire.Write(legacy)));
        using var first = InstallationPackages.Open(PathFor(app), legacy with { Extensions = null });
        Assert.False(first.HasExtensions);
        Assert.Equal("tickets", first.ApplicationId);
        var profile = legacy with { Packages = [extra], ApplicationModule = "tickets" };
        using var packages = InstallationPackages.Open(PathFor(app), profile);
        Assert.True(packages.HasExtensions);
        Assert.Equal("tickets", packages.ApplicationId);
        Assert.Equal(new[] { "tickets", "access", "metrics", "xml", "echo" }, packages.Modules.Select(module => module.Id));
        var builder = new ProfileBuilder();
        foreach (var module in packages.Modules) builder.Add(module);
        using var root = builder.Build().Start();
        Assert.NotNull(root.Get<Platform.Contracts.IApplication>());
        Assert.NotEqual(legacy.Fingerprint(), profile.Fingerprint());
        packages.Dispose();
        Assert.Throws<ObjectDisposedException>(() => packages.Modules.ToArray());
    }

    [Fact]
    public async Task Executable_starts_with_legacy_and_multiple_package_profiles()
    {
        var app = typeof(Tickets).Assembly;
        var pin = Pin(app);
        var extension = Pin(typeof(Adapters.Extensions.XmlModule).Assembly);
        var extra = Pin(typeof(EchoModule.Echo).Assembly);
        var config = Path.Combine(Path.GetDirectoryName(app.Location)!, Guid.NewGuid() + ".json");
        var data = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        var profile = new Installation(pin, "tenant", "instance", new Owner("a", 1));
        try
        {
            foreach (var installation in new[] { profile, profile with { Packages = [extension, extra] } })
            {
                File.WriteAllText(config, Wire.Write(installation));
                var entry = typeof(Installation).Assembly.EntryPoint!;
                await Task.Run(() => entry.Invoke(null, [new[] { config, data, "operator", "assemblies" }]));
            }
        }
        finally
        {
            File.Delete(config);
            if (Directory.Exists(data)) Directory.Delete(data, true);
        }
    }

    [Fact]
    public void Invalid_package_set_fails_before_profile_can_start()
    {
        var app = typeof(Tickets).Assembly;
        var pin = Pin(app);
        var extra = Pin(typeof(EchoModule.Echo).Assembly);
        var profile = new Installation(pin, "tenant", "instance", new Owner("a", 1));
        Assert.Throws<InvalidDataException>(() => InstallationPackages.Open(PathFor(app), profile with { Packages = [pin] }));
        Assert.Throws<InvalidDataException>(() => InstallationPackages.Open(PathFor(app), profile with { Packages = [extra with { Sha256 = "bad" }] }));
        Assert.Throws<InvalidOperationException>(() => InstallationPackages.Open(PathFor(app), profile with { ApplicationModule = "missing" }));
    }
}
