using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class ServerStopLifecycle(Func<IExecutionLifetime> server) : IHostedLifecycleService
{
    private readonly Func<IExecutionLifetime> _server = server ?? throw new ArgumentNullException(nameof(server));
    private readonly object _gate = new();
    private ServerStopMode? _mode;
    private Task? _hardStop;

    public bool TryRequest(ServerStopMode mode)
    {
        lock (_gate)
        {
            if (_mode is not null) return false;
            _mode = mode;
            return true;
        }
    }

    // The host runs StoppingAsync before ServerLifetime.StopAsync, which handles the default soft stop.
    public Task StoppingAsync(CancellationToken cancellationToken)
    {
        lock (_gate)
        {
            _mode ??= ServerStopMode.Soft;
            return _mode == ServerStopMode.Hard
                ? (_hardStop ??= StopHard()).WaitAsync(cancellationToken)
                : Task.CompletedTask;
        }
    }

    private async Task StopHard()
    {
        var server = _server();
        if (server.IsRunning) await server.HardStop().ConfigureAwait(false);
    }

    public Task StartingAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

internal enum ServerStopMode
{
    Soft,
    Hard
}
