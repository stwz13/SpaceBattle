namespace SpaceBattle.Lib;

internal sealed class RebalanceRouting
{
    private Func<string, ICommandTarget>? _replacement;

    public Func<string, ICommandTarget> WithFallback(Func<string, ICommandTarget> fallback)
    {
        ArgumentNullException.ThrowIfNull(fallback);
        return gameId => (_replacement ?? fallback)(gameId);
    }

    public void Use(Func<string, ICommandTarget> replacement)
    {
        ArgumentNullException.ThrowIfNull(replacement);
        _replacement = replacement;
    }
}
