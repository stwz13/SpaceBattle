namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyServerRuntime(WorldOptions world, QueueOptions queues, PlacementOptions placement) : ICommand
{
    internal bool OwnsTopology { get; init; } = true;
    internal IGameInputFacade Input { get; init; } = GameInputFacade.Default;
    internal IGameSnapshotFormatWriter? SnapshotWriter { get; init; }
    internal Func<IReadOnlyList<ICommandSerializer>, ICommandSnapshotCodec>? CommandSnapshotCodecFactory { get; init; }

    private readonly IGameIdAdmission? _admission;

    internal RegisterIoCDependencyServerRuntime(WorldOptions world, QueueOptions queues, PlacementOptions placement, IGameIdAdmission admission) : this(world, queues, placement) =>
        _admission = admission ?? throw new ArgumentNullException(nameof(admission));

    public void Execute()
    {
        new RegisterIoCDependencyGameSnapshot(world.OptionalItemProperties)
        {
            Input = Input,
            Writer = SnapshotWriter,
            CommandSnapshotCodecFactory = CommandSnapshotCodecFactory
        }.Execute();
        new RegisterIoCDependencyGameItems().Execute();
        world.ItemKinds.ToList().ForEach(kind => new RegisterIoCDependencyItemKind(kind.Key, kind.Value).Execute());
        new RegisterIoCDependencyItemKindDefinitions(world.ItemKindDefinitionsPath, world.ItemKinds).Execute();
        new RegisterIoCDependencyManagedGames { Admission = _admission }.Execute();
        new RegisterIoCDependencyGameTransfer(queues.InboxCapacity).Execute();
        if (placement.LoadTolerance is { } tolerance) new RegisterIoCDependencyBoundedLoadRouting(tolerance, placement.LoadProbes).Execute();
        if (!OwnsTopology) return;
        new RegisterIoCDependencyRebalancing().Execute();
        new RegisterIoCDependencyThreadRemoval().Execute();
    }
}
