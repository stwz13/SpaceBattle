using App;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyBattleObservation : ICommand
{
    private const string Projection = "Battle.Observation.Project";

    public void Execute() => IoCRegistrar.Register(Projection, _ => new BattleObservation(BattleSimulationModule.ReadOutcome(),
        Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage).GetSnapshot().Select(ReadItem).OfType<BattleObservedItem>()
            .OrderBy(item => item.Id, StringComparer.Ordinal).ToArray()));

    public static BattleObservation ReadCurrent() => Ioc.Resolve<BattleObservation>(Projection);

    private static BattleObservedItem? ReadItem(IGameItem item)
    {
        var id = BattleItemProperties.Read<string>(item, SerializationDependencies.IdProperty);
        var kind = BattleItemProperties.Read<string>(item, SerializationDependencies.KindProperty);
        if (id is null || kind is null) return null;
        return new BattleObservedItem(id, kind, BattleItemProperties.Read<string>(item, "Owner"),
            BattleItemProperties.Read<Vector>(item, "Position")?.Coordinates.ToArray(),
            BattleItemProperties.Read<Angle>(item, "Direction")?.Numerator, BattleItemProperties.IsDestroyed(item));
    }
}
