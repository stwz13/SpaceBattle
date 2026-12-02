using App;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyBattleObservation : ICommand, IServerExtension
{
    private const string Projection = "Battle.Observation.Project";

    public void Configure(ServerExtensionRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        registration.AfterCommands(_ => Execute());
    }

    public void Execute() => IoCRegistrar.Register(Projection, _ => new BattleObservation(BattleSimulationModule.ReadOutcome(),
        Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage).GetSnapshot().Select(ReadItem).OfType<BattleObservedItem>()
            .OrderBy(item => item.Id, StringComparer.Ordinal).ToArray()));

    public static BattleObservation ReadCurrent() => Ioc.Resolve<BattleObservation>(Projection);

    public static Func<BattleObservation> ProjectWith(IEnumerable<IStateSectionProvider<BattleObservation>> providers)
    {
        var sections = new StateSections<BattleObservation>(providers);
        return () =>
        {
            var snapshot = ReadCurrent();
            return sections.HasProviders ? snapshot with { Sections = sections.Read(snapshot) } : snapshot;
        };
    }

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
