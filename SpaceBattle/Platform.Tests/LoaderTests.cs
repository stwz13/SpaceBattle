using System.Reflection;
using System.Security.Cryptography;
using Platform.Contracts;
using Platform.Loader;
using Platform.Runtime;
using SpaceBattle.Lib;

namespace Platform.Tests;

public sealed class LoaderTests
{
    private static PackageIdentity Pin(Assembly assembly) => new(assembly.GetName().Name!,
        assembly.GetName().Version!.ToString(), Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(assembly.Location))));

    [Fact]
    public async Task Installed_package_is_pinned_and_failed_replacement_preserves_active_instance()
    {
        var dll = typeof(EchoModule.Echo).Assembly;
        var pin = Pin(dll);
        using var package = ApplicationPackage.Open(dll.Location, pin);
        Assert.Equal(pin, package.Identity);
        var module = Assert.Single(package.Modules);
        Assert.NotSame(dll, module.GetType().Assembly);
        using var root = new ProfileBuilder().Add(module).Build().Start();
        await using var instance = new SerialInstance<string, string>(root, "echo", "one", new QueueScheduler(), 8);
        Assert.Throws<InvalidDataException>(() => ApplicationPackage.Open(dll.Location, pin with { Sha256 = "bad" }));
        Assert.Throws<InvalidDataException>(() => ApplicationPackage.Open(dll.Location, pin with { Version = "2" }));
        var noModule = typeof(ProfileBuilder).Assembly;
        Assert.Throws<InvalidDataException>(() => ApplicationPackage.Open(noModule.Location, Pin(noModule)));
        var contracts = typeof(IApplicationModule).Assembly;
        Assert.Throws<InvalidDataException>(() => ApplicationPackage.Open(contracts.Location, Pin(contracts)));
        var result = await instance.Execute(new CallContext("echo", "one", Guid.NewGuid(), "operator"), "ready");
        Assert.Equal(new Outcome<string>.Success("ready", 0), result);
    }

    [Fact]
    public void Separate_loads_share_only_the_contract_and_can_be_released()
    {
        var dll = typeof(EchoModule.Echo).Assembly;
        using var a = ApplicationPackage.Open(dll.Location, Pin(dll));
        using var b = ApplicationPackage.Open(dll.Location, Pin(dll));
        Assert.NotEqual(a.Modules.Single().GetType(), b.Modules.Single().GetType());
        a.Dispose();
        Assert.Throws<ObjectDisposedException>(() => a.Modules);
        Assert.Equal("echo", b.Modules.Single().Id);
    }
}
