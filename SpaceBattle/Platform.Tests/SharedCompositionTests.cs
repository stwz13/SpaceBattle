using Platform.Contracts;
using Platform.Loader;
using Adapters.Execution;

namespace Platform.Tests;

public sealed class SharedCompositionTests : IDisposable
{
    private readonly string _data = Directory.CreateTempSubdirectory().FullName;
    private static readonly Installation Settings = new(new PackageIdentity("test", "1", "test"),
        "local", "one", new Owner("node", 1));

    [Fact]
    public async Task Missing_application_is_reported_without_a_hosted_transport()
    {
        var manifest = Path.Combine(_data, "shared.json");
        File.WriteAllText(manifest, Wire.Write(new SharedProfile(new() { ["missing"] = "absent.json" })));
        var failure = await Assert.ThrowsAsync<FileNotFoundException>(() =>
            SharedHost.RunAsync(manifest, _data, "operator", []));
        Assert.Equal(Path.Combine(_data, "absent.json"), failure.FileName);
    }

    [Fact]
    public async Task Profiles_share_dispatch_but_keep_separate_scopes_and_snapshots()
    {
        await using var resources = new ResourceGroup();
        var composition = new SharedComposition(resources, _data, "operator", resources.Own(new WorkerHost(1, 8, 8)));
        var stub = new SessionStub();
        var (session, console) = await composition.Start([stub, new SharedCommandProbe()], []);
        Assert.Equal(Wire.Write("one"), await console.Execute(Wire.Write(new SharedRequest("one", "identify"))));
        await composition.AttachAll(session, [
            ("first", "stub", Settings, [new SharedModuleStub()]),
            ("second", "stub", Settings with { Instance = "two" }, [new SharedModuleStub()])
        ]);
        foreach (var alias in new[] { "first", "second" })
        {
            var result = composition.Registry.Invoke(alias, new Request(Guid.NewGuid(), "step", "5"));
            var reply = await result.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Null(reply.Error);
            Assert.Equal(1, reply.Version);
        }
        var control = composition.Registry.Control("first");
        var snapshot = Path.Combine(_data, "copy.json");
        await control.SaveAsync(snapshot);
        Assert.True(File.Exists(snapshot));
        var id = Guid.NewGuid();
        var receipt = await control.TransferAsync(id, "backup");
        Assert.False(receipt.Committed);
        Assert.Equal(id, Wire.Read<Move>(receipt.Preparation!).Id);
    }

    [Fact]
    public async Task Failure_during_composition_closes_previously_owned_resources()
    {
        var stub = new SessionStub();
        var resources = new ResourceGroup();
        await Assert.ThrowsAsync<InvalidDataException>(async () =>
        {
            await using var owned = resources;
            var host = new SharedComposition(owned, _data, "test", owned.Own(new WorkerHost(1, 8, 8)));
            var (session, _) = await host.Start([stub], []);
            await host.AttachAll(session, [
                ("first", "stub", Settings, [new SlowValidation()]),
                ("duplicate", "stub", Settings, [new SlowValidation()])
            ]);
        });
        Assert.True(stub.Disposed);
        Assert.Throws<ObjectDisposedException>(() => resources.Own(stub));
    }

    [Fact]
    public async Task Missing_shared_server_profile_is_rejected_before_activation()
    {
        var file = Path.Combine(_data, "manifest.json");
        File.WriteAllText(file, Wire.Write(new SharedProfile([], "missing.json")));
        await Assert.ThrowsAsync<FileNotFoundException>(() => HostCommand.ExecuteAsync(["--shared", file, _data, "operator"]));
    }

    public void Dispose() => Directory.Delete(_data, true);
}
