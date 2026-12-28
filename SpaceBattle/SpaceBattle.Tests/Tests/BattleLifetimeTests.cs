using Applications.SpaceBattle;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Lib;
using SpaceBattle.Http;

namespace SpaceBattle.Tests;

public sealed class BattleLifetimeTests
{
    [Fact]
    public async Task Local_profile_runs_checkpoint_without_network()
    {
        await using var workers = new WorkerHost(1, 8, 8);
        await using var profile = await new ProfileBuilder().Add(new SpaceBattleModule()).Build().StartAsync();
        await using var session = await profile.Get<IApplicationInstance>()
            .StartAsync(new WorkerAccess(workers), ["demo"]);
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            await session.ForInstance("demo").SaveAsync(path).WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Contains("demo", await File.ReadAllTextAsync(path));
            await using var other = new WorkerHost(2, 8, 8);
            await using var restored = await new SpaceBattleApplication([]).StartAsync(other, []);
            var target = restored.ForInstance("demo");
            var recovery = Assert.IsAssignableFrom<Platform.Contracts.IInstanceRecovery>(target);
            await recovery.RestoreAsync(path).WaitAsync(TimeSpan.FromSeconds(5));
            await Assert.ThrowsAsync<TransferConflictException>(() => recovery.RestoreAsync(path));
            await Assert.ThrowsAsync<InvalidDataException>(() =>
                ((Platform.Contracts.IInstanceRecovery)restored.ForInstance("another")).RestoreAsync(path));
            var mismatched = new InstanceCheckpoint("spacebattle", "local", "demo").Encode(
                System.Text.Encoding.UTF8.GetBytes("""{"gameId":"other","items":[],"commands":[]}"""));
            await File.WriteAllBytesAsync(path, mismatched);
            await Assert.ThrowsAsync<InvalidDataException>(() => recovery.RestoreAsync(path));
            var copy = path + ".copy";
            try { await target.SaveAsync(copy); }
            finally { File.Delete(copy); File.Delete(copy + ".lock"); }
        }
        finally { File.Delete(path); File.Delete(path + ".lock"); }
    }

    [Fact]
    public async Task Endpoints_share_access_and_only_explicit_shutdown_signals_host()
    {
        await using var workers = new WorkerHost(1, 8, 8);
        var first = new Probe();
        var second = new Probe();
        var server = new SpaceBattleApplication([first, second]);
        await using var session = await server.StartAsync(workers, ["demo"]);
        Assert.Same(first.Access, second.Access);
        await first.DisposeAsync();
        Assert.False(session.Stopping.IsCancellationRequested);
        Assert.NotNull(second.Access.Receiver(new PlayerIdentity("pilot", "demo", false)));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => second.Access.Tokens.Validate("bad"));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => second.Access.Transfer("demo", "missing"));
        second.Access.RequestStop();
        Assert.True(session.Stopping.IsCancellationRequested);
        await session.DisposeAsync();
        Assert.True(second.Closed);
        Assert.Equal(2, workers.AddWorker());
        Assert.Throws<ArgumentNullException>(() => new SpaceBattleApplication(null!));
    }

    [Fact]
    public async Task Failed_open_releases_earlier_endpoints_and_pool_remains_usable()
    {
        await using var workers = new WorkerHost(1, 8, 8);
        var first = new Probe();
        var server = new SpaceBattleApplication([first, new Probe(true)]);
        await Assert.ThrowsAsync<IOException>(() => server.StartAsync(workers, ["demo"]));
        Assert.True(first.Closed);
        await workers.Rebalance().WaitAsync(TimeSpan.FromSeconds(5));
        await using var retry = await new SpaceBattleApplication([]).StartAsync(workers, ["demo"]);
    }

    [Fact]
    public void Eager_http_plugin_cannot_resolve_an_unstarted_application()
    {
        var services = new ServiceCollection();
        new HttpSessionServices().Register(services);
        using var provider = services.BuildServiceProvider();
        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<IBattleApplication>());
    }

    [Theory]
    [InlineData("minimal")]
    [InlineData("full")]
    public async Task Http_opens_after_application_start(string profile)
    {
        await using var workers = new WorkerHost(1, 8, 8);
        var server = new SpaceBattleApplication([], new HttpBattleProfile());
        await using var session = await server.StartAsync(workers, ["--Server:Profile=" + profile, "--urls=http://127.0.0.1:0", "--Server:Jwt:Secret=" + AuthenticationTests.Secret]);
        Assert.False(session.Stopping.IsCancellationRequested);
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            session.ForInstance("demo").TransferAsync(Guid.NewGuid(), "missing"));
    }

    [Fact]
    public async Task A_transferred_id_cannot_be_restored_under_its_previous_owner()
    {
        await using var workers = new WorkerHost(1, 8, 8);
        var policy = new Admission();
        await using var session = await new SpaceBattleApplication([], policy).StartAsync(workers, []);
        var recovery = (Platform.Contracts.IInstanceRecovery)session.ForInstance("reserved");
        var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            var codec = new InstanceCheckpoint("spacebattle", "local", "reserved");
            await File.WriteAllBytesAsync(path, codec.Encode("""{"gameId":"reserved","items":[],"commands":[]}"""u8.ToArray()));
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => recovery.RestoreAsync(path));
            Assert.Equal("owned elsewhere", error.Message);
        }
        finally { File.Delete(path); }
    }

    private sealed class Admission : IBattleProfile, IBattleExtension, IGameIdAdmission
    {
        public string? Denial(string gameId) => "owned elsewhere";
        public void Configure(BattleExtensionRegistration registration) => registration.AddAdmission(this);
        public BattleSetup Prepare(IBattleBinding binding, string[] arguments, ResourceGroup resources) =>
            new(new BattleOptions(), [binding, this], GameInputFacade.Default, _ => Moq.Mock.Of<IPlayerTokenValidator>());
    }

    private sealed class Probe(bool fail = false) : IBattleTransport, IAsyncDisposable
    {
        public BattleAccess Access { get; private set; } = null!;
        public bool Closed { get; private set; }
        public Task<IAsyncDisposable> OpenAsync(BattleAccess access, string[] arguments)
        {
            Access = access;
            return fail ? throw new IOException() : Task.FromResult<IAsyncDisposable>(this);
        }
        public ValueTask DisposeAsync()
        {
            Closed = true;
            return ValueTask.CompletedTask;
        }
    }
}
