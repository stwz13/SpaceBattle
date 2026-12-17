namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyServerRuntime(ServerOptions options) : ICommand
{
    internal IGameInputFacade Input { get; init; } = GameInputFacade.Default;
    internal IGameSnapshotFormatWriter? SnapshotWriter { get; init; }
    internal Func<IReadOnlyList<ICommandSerializer>, ICommandSnapshotCodec>? CommandSnapshotCodecFactory { get; init; }

    private readonly IGameIdAdmission? _admission;

    internal RegisterIoCDependencyServerRuntime(ServerOptions options, IGameIdAdmission admission) : this(options) =>
        _admission = admission ?? throw new ArgumentNullException(nameof(admission));

    public void Execute()
    {
        new RegisterIoCDependencyGameSnapshot(options.World.OptionalItemProperties)
        {
            Input = Input,
            Writer = SnapshotWriter,
            CommandSnapshotCodecFactory = CommandSnapshotCodecFactory
        }.Execute();
        new RegisterIoCDependencyGameItems().Execute();
        options.World.ItemKinds.ToList().ForEach(kind => new RegisterIoCDependencyItemKind(kind.Key, kind.Value).Execute());
        new RegisterIoCDependencyItemKindDefinitions(options.World.ItemKindDefinitionsPath, options.World.ItemKinds).Execute();
        new RegisterIoCDependencyManagedGames { Admission = _admission }.Execute();
        new RegisterIoCDependencyGameTransfer(options.Queues.InboxCapacity).Execute();
        new RegisterIoCDependencyRebalancing().Execute();
        if (options.Placement.LoadTolerance is { } tolerance) new RegisterIoCDependencyBoundedLoadRouting(tolerance, options.Placement.LoadProbes).Execute();
        new RegisterIoCDependencyThreadRemoval().Execute();
    }
}
