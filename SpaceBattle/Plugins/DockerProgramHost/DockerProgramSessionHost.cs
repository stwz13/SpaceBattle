using SpaceBattle.Lib;

namespace SpaceBattle.Http;

/// <summary>Tracks ownership through failed removal and drains outstanding sessions on host shutdown.</summary>
public sealed class DockerProgramSessionHost : BackgroundService
{
    private readonly Dictionary<(string Game, string Player), DockerProgramSession> _open = [];
    private bool _stopping;

    internal IPlayerProgramSession Open(string game, string player, Func<Action, DockerProgramSession> create)
    {
        lock (_open)
        {
            if (_stopping || _open.ContainsKey((game, player)))
                throw new ProgramSandboxUnavailableException("The previous program session is still closing or the server is stopping.");
            var session = create(() => { lock (_open) _open.Remove((game, player)); });
            _open.Add((game, player), session);
            return session;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        // This method owns the timer. Only cancellation can interrupt its wait.
        while (true)
        {
            await timer.WaitForNextTickAsync(stoppingToken);
            DockerProgramSession[] closing;
            lock (_open) closing = _open.Values.Where(session => session.Closing).ToArray();
            await Task.WhenAll(closing.Select(RetryRemoval));
        }
    }

    private static async Task RetryRemoval(DockerProgramSession session)
    {
        try { await session.DisposeAsync(); }
        catch (ProgramSandboxUnavailableException) { /* The session logged the failure and remains registered. */ }
    }

    private static async Task CloseOnStop(DockerProgramSession session, CancellationToken cancellationToken)
    {
        try { await session.DisposeAsync(); }
        catch (ProgramSandboxUnavailableException) when (!cancellationToken.IsCancellationRequested)
        {
            await session.DisposeAsync();
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        DockerProgramSession[] sessions;
        lock (_open)
        {
            _stopping = true;
            sessions = _open.Values.ToArray();
        }
        try { await Task.WhenAll(sessions.Select(session => CloseOnStop(session, cancellationToken))).WaitAsync(cancellationToken); }
        finally { await base.StopAsync(cancellationToken); }
    }
}
