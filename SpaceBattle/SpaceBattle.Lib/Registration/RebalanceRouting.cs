namespace SpaceBattle.Lib;

internal sealed class RebalanceRouting
{
    private Func<string, IServerThread>? _replacement;

    public Func<string, IServerThread> WithFallback(Func<string, IServerThread> fallback)
    {
        ArgumentNullException.ThrowIfNull(fallback);
        return gameId => (_replacement ?? fallback)(gameId);
    }

    public void Use(Func<string, IServerThread> replacement) =>
        _replacement = replacement ?? throw new ArgumentNullException(nameof(replacement));
}
