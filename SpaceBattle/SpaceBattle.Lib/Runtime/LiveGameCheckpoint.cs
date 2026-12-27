namespace SpaceBattle.Lib;

/// <summary>Serialize a single hosted game under the same gate as transfer and topology changes.</summary>
public sealed class LiveGameCheckpoint(IManagedGameRegistry games, SemaphoreSlim lifecycle)
{
    private readonly IManagedGameRegistry _games = games ?? throw new ArgumentNullException(nameof(games));
    private readonly SemaphoreSlim _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));

    public async Task<string> Capture(string id)
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            var host = _games.FindManaged(id);
            if (host.State != GameHostState.Running) throw new InvalidOperationException("Game unavailable.");
            try { return await host.PauseAndSnapshot().ConfigureAwait(false); }
            finally
            {
                if (host.State == GameHostState.Moving) await host.Resume().ConfigureAwait(false);
            }
        }
        finally { _lifecycle.Release(); }
    }
}
