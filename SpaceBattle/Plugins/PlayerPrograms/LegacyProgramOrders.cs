namespace SpaceBattle.Lib;

/// <summary>Compatibility for synchronous construction outside a game scope.
/// The created sender captures its mapper and may be used on another thread.</summary>
public static class LegacyProgramOrders
{
    [ThreadStatic]
    private static IProgramOrderMapper? _current;

    internal static IProgramOrderMapper Mapper => _current ?? throw new InvalidOperationException(
        "An IProgramOrderMapper must be supplied by the game profile or LegacyProgramOrders.Create.");

    public static T Create<T>(IProgramOrderMapper mapper, Func<T> construct)
    {
        ArgumentNullException.ThrowIfNull(mapper);
        ArgumentNullException.ThrowIfNull(construct);
        var previous = _current;
        _current = mapper;
        try { return construct(); }
        finally { _current = previous; }
    }
}
