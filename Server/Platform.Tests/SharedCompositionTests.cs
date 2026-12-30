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
        var (_, console) = await composition.Start([stub, new SharedCommandProbe()], []);
        Assert.Equal(Wire.Write("one"), await console.Execute(Wire.Write(new SharedRequest("one", "identify"))));
        await composition.AttachAll([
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
        var restored = await console.Execute(Wire.Write(new SharedRequest("first", "restore", Path: snapshot)));
        Assert.Contains("Restored", restored);
        await Assert.ThrowsAsync<Rejection>(() =>
            console.Execute(Wire.Write(new SharedRequest("second", "restore", Path: snapshot))));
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
            await host.Start([stub], []);
            await host.AttachAll([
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

    [Fact]
    public async Task Named_applications_route_the_same_id_to_separate_sessions()
    {
        await using var resources = new ResourceGroup();
        var host = new SharedComposition(resources, _data, "operator", resources.Own(new WorkerHost(1, 8, 8)));
        var (_, console) = await host.Start(null, []);
        using var stop = new CancellationTokenSource();
        var left = new SessionStub { Stopping = stop.Token };
        var right = new SessionStub();
        var profile = new SharedProfile([]);
        Assert.Equal(stop.Token, profile.ShutdownToken(stop.Token));
        profile.HostedInstances.Add("first", new("left", ["port1"]));
        profile.HostedInstances.Add("second", new("right", ["port2"]));
        var modules = new Dictionary<string, SessionStub> { ["left"] = left, ["right"] = right };
        await host.StartNamed(console, profile.HostedInstances, key => [modules[key]]);
        Assert.Equal("port1", Assert.Single(left.Arguments));
        Assert.Equal("port2", Assert.Single(right.Arguments));
        var request = new SharedRequest("demo", "save", Path: "file", Transport: "first");
        await console.Execute(Wire.Write(request));
        Assert.Equal("file", left.Saved);
        Assert.Null(right.Saved);
        stop.Cancel();
        Assert.False(profile.ShutdownToken(stop.Token).IsCancellationRequested);
        Assert.True(left.Disposed);
        Assert.False(right.Disposed);
        await Assert.ThrowsAsync<OperationCanceledException>(() => console.Execute(Wire.Write(request)));
        await console.Execute(Wire.Write(request with { Transport = "second" }));
        Assert.Equal("file", right.Saved);
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            console.Execute(Wire.Write(request with { Transport = "missing" })));
    }

    [Fact]
    public async Task Stopping_primary_releases_it_once_while_an_addressed_neighbour_keeps_running()
    {
        await using var resources = new ResourceGroup();
        var host = new SharedComposition(resources, _data, "operator", resources.Own(new WorkerHost(1, 8, 8)));
        using var signal = new CancellationTokenSource();
        var primary = new SessionStub { Stopping = signal.Token };
        var (session, _) = await host.Start([primary], []);
        await host.Attach("other", "stub", Settings, [new SharedModuleStub()]);
        signal.Cancel();
        await session.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(1, primary.Releases);
        Assert.Throws<OperationCanceledException>(() => session.ForInstance("closed"));
        var result = await host.Registry.Invoke("other", new Request(Guid.NewGuid(), "step", "1"));
        Assert.Null(result.Error);
        await resources.DisposeAsync();
        Assert.Equal(1, primary.Releases);
    }

    [Fact]
    public async Task Invalid_application_rolls_back_earlier_sessions()
    {
        var stub = new SessionStub();
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
        {
            await using var resources = new ResourceGroup();
            var host = new SharedComposition(resources, _data, "operator", resources.Own(new WorkerHost(1, 8, 8)));
            var (_, console) = await host.Start(null, []);
            var profiles = new Dictionary<string, HostedInstanceProfile>
            {
                ["ok"] = new("working", []),
                ["invalid"] = new("empty", [])
            };
            var packages = new Dictionary<string, IApplicationModule[]> { ["working"] = [stub], ["empty"] = [] };
            await host.StartNamed(console, profiles, path => packages[path]);
        });
        Assert.True(stub.Disposed);
    }

    [Fact]
    public async Task Non_game_module_uses_the_same_worker_and_owns_only_its_state()
    {
        await using var resources = new ResourceGroup();
        var host = resources.Own(new WorkerHost(1, 8, 8));
        var composition = new SharedComposition(resources, _data, "operator", host);
        var counter = new SharedModuleStub();
        var session = await composition.Attach("counter", counter.Id, Settings, [counter]);
        Assert.False(session.Stopping.IsCancellationRequested);
        Assert.Throws<KeyNotFoundException>(() => session.ForInstance("foreign"));
        Assert.Same(composition.Registry.Control("counter"), session.ForInstance(Settings.Instance));
        var id = await host.Workers.Run("counter", () => Environment.CurrentManagedThreadId, default);
        var request = new Request(Guid.NewGuid(), "step", "2");
        var reply = await composition.Registry.Invoke("counter", request).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Null(reply.Error);
        Assert.Equal(id, counter.ExecutedOn);
        Assert.Equal(reply, await composition.Registry.Invoke("counter", request));
    }

    [Fact]
    public async Task Failed_publication_disposes_only_new_session_and_address_can_be_reused()
    {
        await using var resources = new ResourceGroup();
        var workers = resources.Own(new WorkerHost(1, 8, 8));
        var host = new SharedComposition(resources, _data, "operator", workers);
        var first = await host.Attach("one", "native", Settings, [new NativeModule()]);
        var duplicate = new NativeModule();
        await Assert.ThrowsAsync<InvalidDataException>(() => host.Attach("other", "native", Settings, [duplicate]));
        Assert.True(duplicate.Session.Closed);
        var request = new Request(Guid.NewGuid(), "ping", "");
        Assert.Equal(request.Id, (await host.Registry.Invoke("one", request)).Id);
        await first.DisposeAsync();
        Assert.Throws<KeyNotFoundException>(() => host.Registry.Control("one"));
        var retry = await host.Attach("one", "native", Settings, [new NativeModule()]);
        await first.DisposeAsync();
        Assert.Same(retry.ForInstance("one"), host.Registry.Control("one"));
    }

    [Fact]
    public async Task Addressed_shutdown_unpublishes_the_instance_before_host_exit()
    {
        await using var resources = new ResourceGroup();
        using var stop = new CancellationTokenSource();
        var host = new SharedComposition(resources, _data, "operator", resources.Own(new WorkerHost(1, 8, 8)));
        var native = new NativeModule();
        native.Session.Stopping = stop.Token;
        await host.Attach("native", "app", Settings, [native]);
        stop.Cancel();
        Assert.Throws<KeyNotFoundException>(() => host.Registry.Control("native"));
        Assert.True(native.Session.Closed);
        await host.Attach("native", "app", Settings, [new NativeModule()]);
    }

    [Fact]
    public async Task Incompatible_provider_is_rejected_before_start_and_publication()
    {
        await using var resources = new ResourceGroup();
        var host = new SharedComposition(resources, _data, "operator", resources.Own(new WorkerHost(1, 8, 8)));
        var invalid = new SessionStub();
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            host.Attach("bad", "bad", Settings, [invalid]));
        Assert.Contains(nameof(StartRequestSession), error.Message);
        Assert.Throws<KeyNotFoundException>(() => host.Registry.Control("bad"));
        Assert.True(invalid.Disposed);
        Assert.Throws<ArgumentNullException>(() => new ProfileBuilder().WhenProvided<IApplication>(null!));
    }

    [Fact]
    public async Task Separate_session_is_owned_and_released_before_its_provider()
    {
        await using var resources = new ResourceGroup();
        var host = new SharedComposition(resources, _data, "operator", resources.Own(new WorkerHost(1, 8, 8)));
        var releases = new List<string>();
        var (session, _) = await host.Start([new SeparateProvider(releases)], []);
        await session.DisposeAsync();
        await resources.DisposeAsync();
        Assert.Equal(["session", "provider"], releases);
    }

    private sealed class SeparateProvider(List<string> releases) : IApplicationModule, IApplicationInstance, IDisposable
    {
        public string Id => "separate";
        public int SdkVersion => 1;
        public void Configure(IModuleRegistration registration) =>
            registration.ProvideFactory<IApplicationInstance, SeparateProvider>(() => this, Lifetime.Process);
        public Task<IServerSession> StartAsync(IWorkerHost host, string[] arguments) =>
            Task.FromResult<IServerSession>(new SeparateSession(releases));
        public void Dispose() => releases.Add("provider");
    }

    private sealed class SeparateSession(List<string> releases) : IServerSession
    {
        public CancellationToken Stopping => default;
        public IInstanceMaintenance ForInstance(string id) => throw new NotSupportedException();
        public ValueTask DisposeAsync()
        {
            releases.Add("session");
            return ValueTask.CompletedTask;
        }
    }

    private sealed class NativeModule : IApplicationModule
    {
        public string Id => "native";
        public int SdkVersion => 1;
        public NativeSession Session { get; } = new();
        public void Configure(IModuleRegistration registration) =>
            registration.ProvideFactory<StartRequestSession, StartRequestSession>(() => Open, Lifetime.Process);
        private Task<IRequestSession> Open(ProfileScope scope, IWorkerHost host, string[] arguments)
        {
            Assert.False(host is IWorkerCapacity);
            return Task.FromResult<IRequestSession>(Session);
        }
    }

    [Fact]
    public async Task Disposing_an_old_registration_twice_does_not_remove_its_replacement()
    {
        var registry = new InstanceRegistry();
        var address = new Address("app", "tenant", "one");
        await using var first = new NativeSession();
        await using var second = new NativeSession();
        var old = registry.Publish("one", address, first);
        old.Dispose();
        Assert.Throws<KeyNotFoundException>(() => registry.Control("one"));
        using var current = registry.Publish("one", address, second);
        old.Dispose();
        Assert.Same(second.ForInstance("one"), registry.Control("one"));
    }

    private sealed class NativeSession : IRequestSession
    {
        private readonly SessionStub _control = new();
        public bool Closed { get; private set; }
        public CancellationToken Stopping { get; set; }
        public IInstanceMaintenance ForInstance(string id) => _control;
        public Task<Reply> Invoke(Request request) => Task.FromResult(new Reply(request.Id, 1));
        public ValueTask DisposeAsync()
        {
            Closed = true;
            return ValueTask.CompletedTask;
        }
    }

    public void Dispose() => Directory.Delete(_data, true);
}
