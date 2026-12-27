using Platform.Contracts;
using Adapters.Execution;

namespace Platform.Tests;

public sealed class SharedServerTests : IExceptionHandler, ICommand
{
    private Exception? _error;
    void IExceptionHandler.Handle(ICommand command, Exception exception) => _error = exception;
    void ICommand.Execute() { }

    [Fact]
    public async Task Empty_host_owns_and_releases_its_workers_without_application_packages()
    {
        var lifetime = new ResourceGroup();
        var workers = lifetime.Own(new WorkerHost(2, 8, 8));
        try
        {
            var host = new SharedComposition(lifetime, ".", "operator", workers);
            var (session, console) = await host.Start([], []);
            Assert.False(session.Stopping.IsCancellationRequested);
            Assert.Equal(2, workers.Routes.Count);
            var chosen = workers.Routes.Find("key");
            var id = await workers.Workers.Run("key", () => Environment.CurrentManagedThreadId, default)
                .WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(chosen.ThreadId, id);
            await Assert.ThrowsAsync<KeyNotFoundException>(() => console.Execute(
                Wire.Write(new SharedRequest("missing", "save", Path: "unused", Hosted: true))));
            await session.DisposeAsync();
        }
        finally { await lifetime.DisposeAsync(); }
        Assert.Equal(0, workers.Routes.Count);
    }

    [Fact]
    public async Task Closing_the_application_does_not_stop_the_worker_pool()
    {
        await using var host = new WorkerHost(1, 8, 4);
        var errors = (IExceptionHandler)host;
        var error = new IOException();
        Assert.Throws<InvalidOperationException>(() => errors.Handle(this, error));
        var app = host.Attach(this);
        Assert.Throws<InvalidOperationException>(() => host.Attach(this));
        errors.Handle(this, error);
        Assert.Same(error, _error);
        Assert.False(app.IsRunning);
        app.Start();
        app.EnsureRunning();
        Assert.Throws<InvalidOperationException>(app.Start);
        Assert.Equal(1, app.ThreadCount);
        Assert.Same(host.Routes.Find("test"), Assert.Single(app.Threads).Thread);
        await app.SoftStop();
        Assert.Throws<InvalidOperationException>(app.EnsureRunning);
        Assert.Equal(42, await host.Workers.Run("test", () => 42, default));
    }
}
