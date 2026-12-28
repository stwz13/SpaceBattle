namespace SpaceBattle.Lib;

public sealed record BattleSetup(BattleOptions Options, IEnumerable<IBattleExtension> Extensions,
    IGameInputFacade Input, Func<BattleOptions, IPlayerTokenValidator> Validator)
{
    public ISnapshotStore? Snapshots { get; init; }
    public Action? ConfigureCommands { get; init; }
    public ILog? Log { get; init; }
    public IGameSnapshotFormatWriter? Writer { get; init; }
    public Func<string, string, Task> Transfer { get; init; } = (_, _) => throw new KeyNotFoundException("Unknown destination.");
    public Func<IBattleApplication, IEnumerable<IBattleTransport>> Connect { get; init; } = _ => [];

    public BattleApplication Create(IExecutionRegistration execution) =>
        BattleComposition.Create(execution, Options, Snapshots, ConfigureCommands, Log, Extensions, Input, Writer, Validator);

    public static Func<string, string, Task> Transfers(IBattleApplication application,
        IReadOnlyDictionary<string, IRemoteServer> peers) =>
        (id, destination) => peers.TryGetValue(destination, out var target)
            ? application.Runtime.Transfer(id, target) : throw new KeyNotFoundException("Unknown destination.");
}
