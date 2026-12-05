using App;

namespace SpaceBattle.Lib;

public sealed class BattleSimulationModule
{
    private const string Progress = "Battle.Progress";
    private const string TickConfiguration = "Battle.TickConfiguration";
    private readonly IBattleShipClassifier _ships;
    private readonly IProjectileCollisionDetector _collisions;
    private readonly IProjectileHitOrder _hitOrder;
    private readonly WorldMovementRule[] _movementRules;
    private readonly Func<WorldCollisionFrame, ICommand>[] _collisionRules;
    private readonly IProjectileLifecycleFactory _projectileLifecycles;
    private readonly RegisterIoCDependencyBattleRules _battleRules;
    private readonly TimeProvider _clock;
    private readonly Func<IBattleProgressTracker, bool, IBattleExecutionProgress> _createProgress;

    public static IBattleExecutionProgress CreateExecutionProgress(IBattleProgressTracker tracker, bool restoredFailure) =>
        new BattleExecutionProgress(tracker, restoredFailure);

    public BattleSimulationModule(IBattleShipClassifier ships, IProjectileCollisionDetector collisions)
        : this(ships, collisions, ServerOptions.DefaultProjectileMaxTicks, [], []) { }

    public BattleSimulationModule(IBattleShipClassifier ships, IProjectileCollisionDetector collisions,
        int projectileMaxTicks, IEnumerable<WorldMovementRule> movementRules,
        IEnumerable<Func<WorldCollisionFrame, ICommand>> collisionRules, IProjectileHitOrder? hitOrder = null)
        : this(ships, collisions, projectileMaxTicks, movementRules, collisionRules, hitOrder, []) { }

    public BattleSimulationModule(IBattleShipClassifier ships, IProjectileCollisionDetector collisions,
        int projectileMaxTicks, IEnumerable<WorldMovementRule> movementRules,
        IEnumerable<Func<WorldCollisionFrame, ICommand>> collisionRules, IProjectileHitOrder? hitOrder,
        IEnumerable<IBattleRuleFactory> battleRules)
        : this(ships, collisions, projectileMaxTicks, movementRules, collisionRules, hitOrder, battleRules, TimeProvider.System) { }

    public BattleSimulationModule(IBattleShipClassifier ships, IProjectileCollisionDetector collisions,
        int projectileMaxTicks, IEnumerable<WorldMovementRule> movementRules,
        IEnumerable<Func<WorldCollisionFrame, ICommand>> collisionRules, IProjectileHitOrder? hitOrder,
        IEnumerable<IBattleRuleFactory> battleRules, TimeProvider clock)
        : this(ships, collisions, new ProjectileLifetimeFactory(projectileMaxTicks), movementRules,
            collisionRules, hitOrder, battleRules, clock) { }

    public BattleSimulationModule(IBattleShipClassifier ships, IProjectileCollisionDetector collisions,
        IProjectileLifecycleFactory projectileLifecycles, IEnumerable<WorldMovementRule> movementRules,
        IEnumerable<Func<WorldCollisionFrame, ICommand>> collisionRules, IProjectileHitOrder? hitOrder,
        IEnumerable<IBattleRuleFactory> battleRules, TimeProvider clock)
        : this(ships, collisions, projectileLifecycles, movementRules, collisionRules, hitOrder,
            battleRules, clock, CreateExecutionProgress) { }

    public BattleSimulationModule(IBattleShipClassifier ships, IProjectileCollisionDetector collisions,
        IProjectileLifecycleFactory projectileLifecycles, IEnumerable<WorldMovementRule> movementRules,
        IEnumerable<Func<WorldCollisionFrame, ICommand>> collisionRules, IProjectileHitOrder? hitOrder,
        IEnumerable<IBattleRuleFactory> battleRules, TimeProvider clock,
        Func<IBattleProgressTracker, bool, IBattleExecutionProgress> createProgress)
    {
        ArgumentNullException.ThrowIfNull(ships);
        ArgumentNullException.ThrowIfNull(collisions);
        ArgumentNullException.ThrowIfNull(projectileLifecycles);
        ArgumentNullException.ThrowIfNull(movementRules);
        ArgumentNullException.ThrowIfNull(collisionRules);
        ArgumentNullException.ThrowIfNull(battleRules);
        ArgumentNullException.ThrowIfNull(clock);
        _ships = ships;
        _collisions = collisions;
        _hitOrder = hitOrder ?? new SequentialProjectileHitOrder();
        _projectileLifecycles = projectileLifecycles;
        _movementRules = movementRules.ToArray();
        _collisionRules = collisionRules.ToArray();
        _clock = clock;
        _createProgress = createProgress ?? throw new ArgumentNullException(nameof(createProgress));
        _battleRules = new RegisterIoCDependencyBattleRules(battleRules.ToDictionary(
            rule => rule.Name, StringComparer.Ordinal));
    }

    public void Configure()
    {
        var serverScope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Current"));
        _battleRules.Execute();
        IoCRegistrar.Register(TickConfiguration, _ => (Func<string[]>)(() =>
            ScopeExecution.InScope(serverScope, () => Ioc.Resolve<string[]>("Tick.Config"))));
        IoCRegistrar.Register(Progress, _ => (Func<BattleProgress?>)(() => null));
        IoCRegistrar.Register(BattleExecution.Outcome, _ => (Func<BattleOutcome?>)(() => null));
        IoCRegistrar.Register(BattleExecution.RestoredFailure, _ => false);
        IoCRegistrar.Register(RegisterIoCDependencyBattleTickRules.SharedClock, _ => (Func<IBattleElapsed?>)(() => null));
        IoCRegistrar.Register(RegisterIoCDependencyBattleTickRules.RestoredElapsed, _ => TimeSpan.Zero);
        Ioc.Resolve<IMessageInterpreter>(MessagePipelineDependencies.Decorate,
            (Func<IMessageInterpreter, IMessageInterpreter>)(inner =>
                new BattleMessageInterpreter(inner, ReadProgress)));
    }

    internal (IBattleExecutionProgress Progress, BattleMovementHistory History) Install(
        IReadOnlyList<string> participants, BattleProgress? restored, SavedBattleMotion restoredMotion)
    {
        var battle = Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context);
        var storage = battle.Storage;
        RegisterIoCDependencyWorldTicks.BindInputs(Ioc.Resolve<Func<string[]>>(TickConfiguration));
        var rulesProgress = new RuleDrivenBattleProgress(new BattleProgressTracker(participants, restored));
        var progress = _createProgress(rulesProgress, Ioc.Resolve<bool>(BattleExecution.RestoredFailure));
        var execution = Ioc.Resolve<IBattleExecutionPolicy>(BattleExecution.Policy);
        var namedActions = Ioc.Resolve<NamedErrorActions>(ErrorDependencies.NamedActions);
        IoCRegistrar.Register(BattleExecution.Outcome, _ => (Func<BattleOutcome?>)(() => progress.Outcome));
        var projectiles = _projectileLifecycles.Create(storage);
        var battleRules = _battleRules.Install(new BattleRuleContext(projectiles.IsFlying, projectiles.Retire));
        var recovery = Ioc.Resolve<IErrorRecovery>(ErrorDependencies.Recovery, battle.Id);
        var activation = new BattleSimulationActivation(progress, execution, namedActions, recovery);
        var rules = _movementRules.Append(new WorldMovementRule(
            "ProjectileFlight", projectiles.IsFlying, projectiles.Retire)).ToArray();
        var movement = new WorldMovement(rules,
            (action, item) => Ioc.Resolve<ICommand>("Commands.Action", action, item), activation.RecoverMovement);
        var velocity = GeneratedNames.PropertyDependency(typeof(IMoving), typeof(IMoving).GetProperty(nameof(IMoving.Velocity))!);
        Ioc.Resolve<GameObjectRuleBindings>(GameObjectRuleBindings.Dependency).Add(velocity,
            ProjectileLifetime.Kind, item => item.GetProperty(nameof(IMoving.Velocity)), legacy: true);
        new RegisterIoCDependencyBattleMovementControls(movement).Execute();

        var segments = RegisterIoCDependencyWorldCollisionRules.RegisterSegments();
        var tickRules = RegisterIoCDependencyBattleTickRules.Bind(new BattleTickRuleContext(storage, segments, _ships, _collisions), _clock);
        var collisionRules = _collisionRules.Append(frame =>
            new CallbackCommand(() =>
            {
                if (progress.IsInProgress)
                    new CheckProjectileHitsCommand(frame, projectiles.IsFlying, _ships, _collisions, _hitOrder,
                        (projectile, target) => new ErrorPolicyCommand(
                            () => ProjectileHit(projectiles.Retire, projectile, target).Execute(), recovery)).Execute();
            })).Append(frame => new CallbackCommand(() =>
            {
                if (progress.IsInProgress)
                    tickRules.Collide(frame);
            }));
        new RegisterIoCDependencyWorldCollisionRules(collisionRules).Install(segments);
        new RegisterIoCDependencyMovementTracking(segments).Execute();
        var history = new BattleMovementHistory(storage, segments, movement, projectiles, restoredMotion);

        var phases = new BattleTickPhases(progress, _ships, battleRules, tickRules, movement,
            () => Ioc.Resolve<Func<IGameItem, bool>>(MovementDependencies.HasPendingPath.Key),
            projectiles, rulesProgress.Draw, activation.StopAndReport);
        RegisterPhase(WorldCollisionDependencies.Before, phases.Prepare);
        RegisterPhase(MovementDependencies.Advance, phases.Advance);
        RegisterPhase(WorldCollisionDependencies.After, phases.Complete);
        IoCRegistrar.Register(Progress, _ => (Func<BattleProgress?>)(() => progress.Current));
        IoCRegistrar.Register(RuntimeServiceDependencies.ActivateGame, _ =>
            (Func<IManagedGameHost, IGameActivation>)(host => activation.Create(host, tickRules,
                battleRules.Lifecycles(() => progress.Current), () =>
                {
                    foreach (var item in storage.GetSnapshot())
                        movement.Stop(item);
                }, receiver => Ioc.Resolve<LongOperationCommands>(GameTickDependencies.Create, receiver))));
        return (progress, history);
    }

    private static ICommand ProjectileHit(Action<IGameItem> retire, IGameItem projectile, IGameItem target)
    {
        var context = new CommandContext(new Dictionary<string, IGameItem> { ["Source"] = projectile, ["Target"] = target });
        return new MacroCommand([
            Ioc.Resolve<ICommand>(CommandContextDependencies.Action, "Hit", context),
            new CallbackCommand(() => retire(projectile))
        ]);
    }

    private static void RegisterPhase(string key, Action<IReadOnlyCollection<IGameItem>> execute) =>
        IoCRegistrar.Register(key, args => args is [IReadOnlyCollection<IGameItem> items]
            ? new CallbackCommand(() => execute(items))
            : throw new ArgumentException("A tick phase requires a snapshot of game items."));

    public static BattleProgress? ReadProgress() => Ioc.Resolve<Func<BattleProgress?>>(Progress)();

    public static BattleOutcome? ReadOutcome() =>
        Ioc.Resolve<Func<BattleOutcome?>>(BattleExecution.Outcome)();
}
