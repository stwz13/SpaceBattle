namespace SpaceBattle.Lib;

public sealed partial class ServerExtensionRegistration
{
    internal IGameWorldFactory? Worlds { get; private set; }
    internal IGameItemFactory? GameItems { get; private set; }
    internal Func<IReadOnlyList<ICommandSerializer>, ICommandSnapshotCodec>? CommandSnapshotCodecFactory { get; private set; }
    internal Func<IGameQueue>? GameQueues { get; private set; }
    internal IGameRunnerFactory? GameRunners { get; private set; }
    internal Func<IScheduler>? ThreadSchedulers { get; private set; }
    internal Func<int, ICommandQueue>? ThreadInboxes { get; private set; }
    internal IServerThreadTopologyFactory? ThreadTopology { get; private set; }
    internal IServerThreadRemovalExecutor? ThreadRemoval { get; private set; }
    internal IServerThreadLoopFactory? ThreadLoops { get; private set; }

    public void UseBattleContextFactory(IBattleContextFactory factory) =>
        UseGameWorldFactory(new LegacyWorldFactory(factory ?? throw new ArgumentNullException(nameof(factory))));
    public void UseGameWorldFactory(IGameWorldFactory factory) =>
        Worlds = factory ?? throw new ArgumentNullException(nameof(factory));
    public void UseGameItemFactory(IGameItemFactory factory) =>
        GameItems = factory ?? throw new ArgumentNullException(nameof(factory));
    public void UseCommandSnapshotCodecFactory(Func<IReadOnlyList<ICommandSerializer>, ICommandSnapshotCodec> factory) =>
        CommandSnapshotCodecFactory = factory ?? throw new ArgumentNullException(nameof(factory));
    public void UseGameQueueFactory(Func<IGameQueue> factory) =>
        GameQueues = factory ?? throw new ArgumentNullException(nameof(factory));
    public void UseGameRunnerFactory(IGameRunnerFactory factory) =>
        GameRunners = factory ?? throw new ArgumentNullException(nameof(factory));
    public void UseThreadSchedulerFactory(Func<IScheduler> factory) =>
        ThreadSchedulers = factory ?? throw new ArgumentNullException(nameof(factory));
    public void UseThreadInboxFactory(Func<int, ICommandQueue> factory) =>
        ThreadInboxes = factory ?? throw new ArgumentNullException(nameof(factory));
    public void UseThreadTopologyFactory(IServerThreadTopologyFactory factory) =>
        ThreadTopology = factory ?? throw new ArgumentNullException(nameof(factory));
    public void UseThreadRemovalExecutor(IServerThreadRemovalExecutor executor) =>
        ThreadRemoval = executor ?? throw new ArgumentNullException(nameof(executor));
    public void UseThreadLoopFactory(IServerThreadLoopFactory factory) =>
        ThreadLoops = factory ?? throw new ArgumentNullException(nameof(factory));
}
