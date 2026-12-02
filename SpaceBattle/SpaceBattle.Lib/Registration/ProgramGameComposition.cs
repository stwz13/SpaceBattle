using App;

namespace SpaceBattle.Lib;

public static class ProgramGameComposition
{
    public static IProgramTurnReader Reader(Func<string, IGameHost> find, IBattleShipClassifier fleet,
        IEnumerable<IStateSectionProvider<IReadableGameItem>> sections)
    {
        var projection = new ProgramShipProjection(fleet, new StateSections<IReadableGameItem>(sections));
        return new ProgramTurnReader(find, player =>
        {
            if (BattleSimulationModule.ReadProgress()?.IsFinished == true)
                throw new InvalidOperationException("The battle has already finished.");
            return projection.Read(player, Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage),
                Ioc.Resolve<IAuthorizationPolicy>(AuthorizationDependencies.Policy));
        });
    }
}
