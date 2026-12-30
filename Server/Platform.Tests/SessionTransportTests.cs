using Platform.Contracts;

namespace Platform.Tests;

public sealed class SessionTransportTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Adapters_share_one_owner_and_close_before_it_even_on_partial_failure(bool fail)
    {
        await using var lifetime = new ResourceGroup();
        var app = new SessionStub();
        var closed = new List<string>();
        var profile = new SharedProfile([], "primary");
        profile.Transports.Add("a", new("one", ["one"]));
        profile.Transports.Add("b", new("two", ["two"]));
        var bindings = new TransportBindings(profile, path => [new Adapter(app, closed, fail && path == "two")]);
        var host = new SharedComposition(lifetime, ".", "operator", lifetime.Own(new WorkerHost(1, 8, 8)), bindings);
        if (fail)
        {
            await Assert.ThrowsAsync<IOException>(() => host.Start([app], []));
            Assert.Equal(["one"], closed);
        }
        else
        {
            var (session, _) = await host.Start([app], []);
            Assert.Equal("two", app.Selected);
            await session.DisposeAsync();
            Assert.Equal(["two", "one"], closed);
        }
        Assert.Equal(1, app.Releases);
    }

    [Fact]
    public void Missing_transport_target_is_rejected_before_activation()
    {
        var profile = new SharedProfile([]);
        profile.Transports.Add("orphan", new("file", [], "absent"));
        Assert.Throws<KeyNotFoundException>(() => new TransportBindings(profile, _ => []));
        Assert.Throws<ArgumentNullException>(() => new TransportBindings(null!, _ => []));
        Assert.Throws<ArgumentNullException>(() => new TransportBindings(profile, null!));
    }

    private sealed class Adapter(SessionStub owner, List<string> closed, bool fail)
        : ISessionTransport<SessionAccess>, IApplicationModule
    {
        public string Id => "adapter";
        public int SdkVersion => 1;
        public void Configure(IModuleRegistration registration) =>
            registration.ProvideFactory<ISessionTransport<SessionAccess>, Adapter>(() => this, Lifetime.Process);

        public Task<IAsyncDisposable> OpenAsync(SessionAccess access, string[] arguments)
        {
            var name = Assert.Single(arguments);
            Assert.Same(owner, access.ForInstance(name));
            if (fail) throw new IOException();
            return Task.FromResult<IAsyncDisposable>(new Listener(() =>
            {
                Assert.False(owner.Disposed);
                closed.Add(name);
            }));
        }
    }

    private sealed class Listener(Action close) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() { close(); return ValueTask.CompletedTask; }
    }
}
