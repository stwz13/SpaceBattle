using App;

namespace SpaceBattle.Lib;

public static class ProgramGameComposition
{
    public static IProgramTurnReader Reader(Func<string, IGameHost> find, IBattleShipClassifier? fleet,
        IEnumerable<IStateSectionProvider<IReadableGameItem>> sections)
    {
        var state = new StateSections<IReadableGameItem>(sections);
        return new ProgramTurnReader(find, player =>
        {
            if (BattleState.ReadProgress()?.IsFinished == true)
                throw new InvalidOperationException("The battle has already finished.");
            var classifier = TransactionScopeBindings.Inherited().Any(scope => scope.ContainsKey(BattleMechanicDependencies.Ships))
                ? Ioc.Resolve<IBattleShipClassifier>(BattleMechanicDependencies.Ships) : fleet;
            var projection = new ProgramShipProjection(classifier, state);
            return projection.Read(player, Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage),
                Ioc.Resolve<IAuthorizationPolicy>(AuthorizationDependencies.Policy));
        });
    }
}
