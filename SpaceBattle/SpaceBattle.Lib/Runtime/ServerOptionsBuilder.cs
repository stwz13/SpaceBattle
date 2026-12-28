namespace SpaceBattle.Lib;

public sealed class ServerOptionsBuilder
{
    private readonly ServerOptions _seed;
    private readonly List<Action<ServerOptions>> _steps = [];

    public ServerOptionsBuilder() : this(new ServerOptions()) { }

    public ServerOptionsBuilder(ServerOptions seed) =>
        _seed = Copy(seed ?? throw new ArgumentNullException(nameof(seed)));

    public ServerOptionsBuilder Configure(Action<ServerOptions> step)
    {
        _steps.Add(step ?? throw new ArgumentNullException(nameof(step)));
        return this;
    }

    public ServerOptions Build()
    {
        var options = Copy(_seed);
        foreach (var step in _steps) step(options);
        ArgumentOutOfRangeException.ThrowIfLessThan(options.Transfers.BufferCapacity, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(options.Scheduling.QuantumMilliseconds);
        // A contributor may retain the draft or supply its own collections.
        return Copy(options);
    }

    private static ServerOptions Copy(ServerOptions source) => new()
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
