using App;

namespace SpaceBattle.Lib;

public sealed class BattleSimulationModule
{
    private const string Progress = "Battle.Progress";
    private readonly IBattleShipClassifier _ships;
    private readonly IProjectileCollisionDetector _collisions;
    private readonly IBattleTimePolicy _defaultPolicy = new BattleTimePolicy(null);
    private readonly TimeProvider _clock = TimeProvider.System;

    public BattleSimulationModule(IBattleShipClassifier ships, IProjectileCollisionDetector collisions)
    {
        ArgumentNullException.ThrowIfNull(ships);
        ArgumentNullException.ThrowIfNull(collisions);
        _ships = ships;
        _collisions = collisions;
    }

    public BattleSimulationModule(IBattleShipClassifier ships, IProjectileCollisionDetector collisions,
        Func<BattleLimits?> defaults, TimeProvider clock) : this(ships, collisions)
    {
        ArgumentNullException.ThrowIfNull(defaults);
        _defaultPolicy = new BattleTimePolicy(defaults());
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public void Configure()
    {
        var serverScope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Current"));
        new RegisterIoCDependencyLongOperations().Execute();
        new RegisterIoCDependencyWorldTicks(() =>
            ScopeExecution.InScope(serverScope, () => Ioc.Resolve<string[]>("Tick.Config"))).Execute();
        IoCRegistrar.Register(Progress, _ => (Func<BattleProgress?>)(() => null));
        IoCRegistrar.Register(BattleExecution.Outcome, _ => (Func<BattleOutcome?>)(() => null));
        IoCRegistrar.Register(BattleExecution.RestoredFailure, _ => false);
        new RegisterIoCDependencyBattleTiming(_defaultPolicy, _clock).Execute();
        Ioc.Resolve<IMessageInterpreter>(MessagePipelineDependencies.Decorate,
            (Func<IMessageInterpreter, IMessageInterpreter>)(inner =>
                new BattleMessageInterpreter(inner, ReadProgress)));
    }

    internal IBattleProgressTracker Install(IReadOnlyList<string> participants, BattleProgress? restored,
        IReadOnlyList<SavedMovement> restoredPaths)
    {
        var storage = Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context).Storage;
        var progress = new BattleProgressTracker(participants, restored);
        progress.Failed = Ioc.Resolve<bool>(BattleExecution.RestoredFailure);
        BattleOutcome Outcome() => BattleOutcome.From(progress.Current, progress.Failed);
        var execution = Ioc.Resolve<IBattleExecutionPolicy>(BattleExecution.Policy);
        var namedActions = Ioc.Resolve<NamedErrorActions>(ErrorDependencies.NamedActions);
        IoCRegistrar.Register(BattleExecution.Outcome, _ => (Func<BattleOutcome?>)Outcome);
        var flights = new ProjectileFlights(IsFlyingProjectile, Movement);
        var timing = Ioc.Resolve<IBattleTiming>(BattleTimingDependencies.Create);
        IoCRegistrar.Register(BattleTimingDependencies.Save, _ => (Func<BattleTimingSnapshot>)timing.Save);
        IMovementOperationControl? movements = null;
        BattleTickRules? tickRules = null;
        new RegisterIoCDependencyWorldCollisionRules([frame =>
            new CallbackCommand(() =>
            {
                if (IsInProgress(progress.Current))
                    new CheckProjectileHitsCommand(frame, IsFlyingProjectile, _ships, _collisions,
                        (projectile, target) => ProjectileHit(storage, flights.Stop, projectile, target)).Execute();
            }), frame => new CallbackCommand(() =>
            {
                if (IsInProgress(progress.Current)) tickRules?.Collide(frame);
            })]).Execute();
        var segments = Ioc.Resolve<WorldMovementSegments>(WorldCollisionDependencies.MovementSegments);
        tickRules = RegisterIoCDependencyBattleTickRules.Bind(new BattleTickRuleContext(storage, segments, _ships, _collisions), timing);
        var history = new BattleMovementHistory(storage, segments, restoredPaths);

        Action stop = () => { };
        Action finish = () => { };
        RegisterPhase(WorldCollisionDependencies.Before, items => new CallbackCommand(() =>
        {
            history.Restore();
            progress.Observe(items.Where(_ships.IsShip));
            if (IsInProgress(progress.Current))
            {
                timing.Start();
                tickRules.Prepare(items);
                RemoveExpiredProjectiles(storage, flights, timing.ExpiredProjectiles(items.Where(IsFlyingProjectile)));
                flights.Update(items);
            }
        }));
        RegisterPhase(WorldCollisionDependencies.After, items => new CallbackCommand(() =>
        {
            if (IsInProgress(progress.Current)) tickRules.Complete(items);
            foreach (var ship in items.Where(_ships.IsShip).Where(BattleItemProperties.IsDestroyed))
                movements?.Stop(ship);
            progress.Observe(items.Where(_ships.IsShip));
            if (timing.IsBattleExpired) progress.FinishAsDraw();
            if (progress.Current.IsFinished)
            {
                movements?.StopAll();
                stop();
                finish();
            }
        }));
        IoCRegistrar.Register(Progress, _ => (Func<BattleProgress?>)(() => progress.Current));
        IoCRegistrar.Register(BattleMovementHistory.Dependency, _ => history);
        IoCRegistrar.Register(RuntimeServiceDependencies.ActivateGame, _ =>
            (Func<IManagedGameHost, GameActivation>)(host =>
            {
                var owner = host.Thread;
                var runner = host.Runner;
                finish = () => execution.Complete(host, Outcome());
                void FailBattle()
                {
                    if (progress.Current.IsFinished) return;
                    progress.Fail();
                    movements?.StopAll();
                    stop();
                    finish();
                }
                var receiver = new CommandReceiver(command =>
                {
                    if (!owner.IsStopping)
                        runner.Post(new TransientGameCommand(command));
                });
                var movement = execution.Protect(receiver, host.Id, BattleOperation.Movement, () => { });
                movement = namedActions.Protect(movement, host.Id, FailureSite.Movement);
                new RegisterIoCDependencyLongMovement(movement, CreateMovementStep, segments.Record).Execute();
                movements = Ioc.Resolve<IMovementOperationControl>(MovementDependencies.OperationControl);
                var tick = execution.Protect(receiver, host.Id, BattleOperation.Tick, FailBattle);
                tick = namedActions.Protect(tick, host.Id, FailureSite.Tick, FailBattle);
                var ticks = Ioc.Resolve<LongOperationCommands>(GameTickDependencies.Create, tick);
                stop = () =>
                {
                    timing.Pause();
                    ticks.Stop.Execute();
                    flights.StopAll();
                };
                return new GameActivation(() =>
                {
                    if (progress.Current.IsFinished) finish();
                    if (IsInProgress(progress.Current)) timing.Start();
                    if (!progress.Current.IsFinished)
                        ticks.Start.Execute();
                }, stop);
            }));
        return progress;
    }

    private static bool IsInProgress(BattleProgress progress) => progress.HasStarted && !progress.IsFinished;

    private static void RemoveExpiredProjectiles(IGameItemStorage storage, ProjectileFlights flights, IEnumerable<IGameItem> expired)
    {
        foreach (var projectile in expired)
        {
            flights.Stop(projectile);
            projectile.SetProperty(nameof(IDestructible.Destroyed), true);
            storage.Remove((string)projectile.GetProperty(SerializationDependencies.IdProperty));
        }
    }

    private static bool IsProjectile(IGameItem item) =>
        BattleItemProperties.Read<string>(item, SerializationDependencies.KindProperty) == "Projectile";

    private static bool IsFlyingProjectile(IGameItem item) => IsProjectile(item) &&
        !BattleItemProperties.IsDestroyed(item) &&
        !string.IsNullOrWhiteSpace(BattleItemProperties.Read<string>(item, "Owner"));

    private static ICommand CreateMovementStep(IGameItem item) => IsProjectile(item)
        ? new MoveCommand(new ProjectileMovementAdapter(item))
        : RegisterIoCDependencyLongMovement.ConfiguredMovement(item);

    private static LongOperationCommands Movement(IGameItem item) =>
        Ioc.Resolve<LongOperationCommands>(MovementDependencies.CreateOperation, item);

    private static ICommand ProjectileHit(IGameItemStorage storage, Action<IGameItem> stopFlight,
        IGameItem projectile, IGameItem target)
    {
        var context = new CommandContext(new Dictionary<string, IGameItem> { ["Source"] = projectile, ["Target"] = target });
        return new MacroCommand([
            Ioc.Resolve<ICommand>(CommandContextDependencies.Action, "Hit", context),
            new CallbackCommand(() =>
            {
                target.SetProperty(nameof(IDestructible.Destroyed), true);
                stopFlight(projectile);
                projectile.SetProperty(nameof(IDestructible.Destroyed), true);
                storage.Remove((string)projectile.GetProperty(SerializationDependencies.IdProperty));
            })
        ]);
    }

    private static void RegisterPhase(string key, Func<IReadOnlyCollection<IGameItem>, ICommand> create) =>
        IoCRegistrar.Register(key, args => args is [IReadOnlyCollection<IGameItem> items]
            ? create(items)
            : throw new ArgumentException("A tick phase requires a snapshot of game items."));

    public static BattleOutcome? ReadOutcome() =>
        Ioc.Resolve<Func<BattleOutcome?>>(BattleExecution.Outcome)();

    public static BattleProgress? ReadProgress() => Ioc.Resolve<Func<BattleProgress?>>(Progress)();
}
