namespace SpaceBattle.Lib;

public sealed partial class BattleExtensionRegistration
{
    internal IGameWorldFactory? Worlds { get; private set; }
    internal IGameItemFactory? GameItems { get; private set; }
    internal Func<IReadOnlyList<ICommandSerializer>, ICommandSnapshotCodec>? CommandSnapshotCodecFactory { get; private set; }
    internal Func<IGameQueue>? GameQueues { get; private set; }
    internal IGameRunnerFactory? GameRunners { get; private set; }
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
}
