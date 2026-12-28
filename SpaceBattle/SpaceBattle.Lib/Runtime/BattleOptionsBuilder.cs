namespace SpaceBattle.Lib;

public sealed class BattleOptionsBuilder
{
    private readonly BattleOptions _seed;
    private readonly List<Action<BattleOptions>> _steps = [];

    public BattleOptionsBuilder() : this(new BattleOptions()) { }

    public BattleOptionsBuilder(BattleOptions seed) =>
        _seed = Copy(seed ?? throw new ArgumentNullException(nameof(seed)));

    public BattleOptionsBuilder Configure(Action<BattleOptions> step)
    {
        _steps.Add(step ?? throw new ArgumentNullException(nameof(step)));
        return this;
    }

    public BattleOptions Build()
    {
        var options = Copy(_seed);
        foreach (var step in _steps) step(options);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Transfers.BufferCapacity, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(options.Scheduling.QuantumMilliseconds);
        // A contributor may retain the draft or supply its own collections.
        return Copy(options);
    }

    private static BattleOptions Copy(BattleOptions source) => new()
    {
        Transfers = source.Transfers with { },
        Placement = source.Placement with { },
        Scheduling = source.Scheduling with { },
        Snapshots = source.Snapshots with { },
        Authorization = source.Authorization.Copy(),
        World = source.World.Copy(),
        ModuleSettings = source.ModuleSettings
    };
}
