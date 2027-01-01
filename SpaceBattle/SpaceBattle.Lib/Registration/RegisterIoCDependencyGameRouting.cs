using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyGameRouting(
    Func<IRouteLookup<ICommandTarget>, ILoadMeter<ICommandTarget>, IRouter<ICommandTarget>> create) : ICommand
{
    public void Execute()
    {
        var games = Ioc.Resolve<IManagedGameRegistry>(RuntimeServiceDependencies.Registry);
        var ring = Ioc.Resolve<IRouteLookup<ICommandTarget>>(RoutingDependencies.Ring);
        var moves = new PlannedMoves<ICommandTarget>();
        var meter = new PlacementLoadMeter<ICommandTarget>(() => games.Games
            .Where(game => game.State.HasLocalOwner)
            .Select(game => (game.Id, moves.Placement(game.Id, game.Thread, game.State.TransferPending)))
            .ToArray());
        var router = create(ring, meter);
        var rebalance = new PlanningRouter<ICommandTarget>(router, moves);
        IoCRegistrar.Register(RoutingDependencies.Thread, args =>
            args.Length == 1 && args[0] is string gameId
                ? router.Route(gameId)
                : throw new ArgumentException("Routing requires the identifier of a game."));
        Ioc.Resolve<RebalanceRouting>(RuntimeServiceDependencies.RebalanceRoute).Use(rebalance.Route);
    }
}
