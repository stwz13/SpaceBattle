using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class BattlePresentationPlugin : IGamePlugin
{
    public void Configure(IGamePluginRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        registration.RequireDependency(BattleServices.Ships);
        registration.RequireDependency(BattleMechanicDependencies.Outcome);
        registration.RegisterService(GameProjections.State, services => _ => JsonSerializer.SerializeToNode(
            BattlePresentation.State(Storage(services), ReadOutcome(services)), BattlePresentation.Json)!.AsObject());
        registration.RegisterService(GameProjections.Result, services => _ =>
            JsonSerializer.SerializeToNode(ReadOutcome(services), BattlePresentation.Json)?.AsObject());
        registration.RegisterService(ProgramTurnProjection.Turn, Turn);
        registration.RegisterService(GameProjections.ProgramTurn, Turn);

        static Func<PlayerIdentity, JsonObject?> Turn(IGamePluginServices services) => player =>
        {
            if (ReadOutcome(services)?.IsFinished == true)
                throw new InvalidOperationException("The battle has already finished.");
            var ships = new ProgramShipProjection(services.Resolve<IBattleShipClassifier>(BattleServices.Ships.Key),
                services.ResolveAll<IProgramShipField>());
            return BattlePresentation.ProgramTurn(player, ships, Storage(services),
                services.Resolve<IAuthorizationPolicy>(AuthorizationDependencies.Policy));
        };
    }

    private static IGameItemStorage Storage(IGamePluginServices services) =>
        services.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);

    private static BattleOutcome? ReadOutcome(IGamePluginServices services) =>
        services.Resolve<Func<BattleOutcome?>>(BattleMechanicDependencies.Outcome.Key)();
}
