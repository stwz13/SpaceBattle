using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class BattleRulesPlugin(TimeProvider clock) : IGamePlugin
{
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public BattleRulesPlugin() : this(TimeProvider.System) { }

    private static readonly GamePluginService<RuleDrivenBattleProgress> Progress =
        GamePluginService<RuleDrivenBattleProgress>.Declare("Plugins.Battle.Progress");
    private static readonly GamePluginService<IBattleShipClassifier> Ships = new(BattleMechanicDependencies.Ships);
    private static readonly GamePluginService<Func<BattleProgress?>> CurrentProgress = new("Battle.Progress");
    private static readonly GamePluginService<BattleRounds> RoundState = GamePluginService<BattleRounds>.Declare("Plugins.Battle.RoundState");

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterItemKind(new GamePluginItemKind("Ship", ["Owner"], serverManaged: false));
        registration.RegisterService(Ships, _ => new BattleShipKindClassifier(["Ship", "Tanker"]));
        registration.RegisterService(Progress, CreateProgress);
        registration.RegisterInitialization(services => services.Resolve<RuleDrivenBattleProgress>(Progress.Key));
        registration.RegisterService(CurrentProgress, services => () => services.Resolve<RuleDrivenBattleProgress>(Progress.Key).Current);
        registration.RegisterService(BattleMechanicDependencies.Outcome, services => () =>
        {
            var progress = services.Resolve<RuleDrivenBattleProgress>(Progress.Key).Current;
            return BattleOutcome.From(progress, failed: false);
        });
        registration.RegisterService(GamePluginDependencies.OrdersEnabled, services =>
            () => !services.Resolve<RuleDrivenBattleProgress>(Progress.Key).Current.IsFinished);
        registration.RegisterService(BattleMechanicDependencies.Clock, _ => new BattleClock(_clock, TimeSpan.Zero));
        registration.RegisterService(RoundState, _ => new BattleRounds(
            ScopeExecution.TryResolve<Func<bool>>(BattleRoundDependencies.TurnDriven.Key, out var turnDriven) && turnDriven()));
        registration.RegisterService(BattleRoundDependencies.Rounds, Rounds);
        registration.RegisterService(BattleRoundDependencies.Control, Rounds);
        registration.RegisterSnapshotSection("battleRound", services => JsonValue.Create(Rounds(services).Number),
            (services, data) => Rounds(services).Restore(data.GetValue<long>()));
        registration.RegisterLifecycle(services =>
        {
            var clock = Clock(services);
            return new GameActivation(() =>
            {
                if (services.Resolve<RuleDrivenBattleProgress>(Progress.Key).Current is { HasStarted: true, IsFinished: false })
                    clock.Start();
            }, clock.Pause);
        });
        registration.RegisterSnapshotSection("battleClock",
            services => JsonValue.Create(services.Resolve<IBattleElapsed>(BattleMechanicDependencies.Clock.Key).Elapsed),
            (services, data) => ((BattleClock)services.Resolve<IBattleElapsed>(BattleMechanicDependencies.Clock.Key))
                .Restore(data.Deserialize<TimeSpan>()));
        registration.RegisterSnapshotSection("battleProgress",
            services => JsonSerializer.SerializeToNode(services.Resolve<RuleDrivenBattleProgress>(Progress.Key).Current),
            (services, data) =>
            {
                var saved = data.Deserialize<BattleProgress>()!;
                services.Resolve<RuleDrivenBattleProgress>(Progress.Key).Restore(saved);
                if (saved is { HasStarted: true, IsFinished: false }) Clock(services).Start();
                ReportCompletion(services, saved);
            });

        registration.RegisterMacro(BattleMechanicDependencies.Tick);
        registration.RegisterMacro(BattleRoundDependencies.Maintenance);
        registration.RegisterMacro(BattleRoundDependencies.Orders);
        registration.RegisterMacro(BattleMechanicDependencies.BeforeMovementMacro);
        registration.RegisterMacro(BattleMechanicDependencies.MovementMacro);
        registration.RegisterMacro(BattleMechanicDependencies.CollisionsMacro);
        registration.RegisterMacro(BattleMechanicDependencies.AfterCollisionsMacro);
        registration.RegisterMacro(BattleMechanicDependencies.ResolveDrawMacro);
        registration.RegisterMacroStep(BattleMechanicDependencies.Tick, "Plugins.Battle.PrepareRound", (services, args) =>
            new CallbackCommand(() =>
            {
                var progress = Observe(services, (IReadOnlyCollection<IGameItem>)args[0]);
                Execute(services, BattleRoundDependencies.Maintenance, args);
                // The tick's item snapshot precedes the orders. A new projectile joins movement next round.
                Execute(services, BattleRoundDependencies.Orders, args);
                Rounds(services).Begin(progress.Current is { HasStarted: true, IsFinished: false });
            }));
        Link(registration, BattleMechanicDependencies.BeforeMovementMacro, "Plugins.Battle.PrepareRound");
        Link(registration, BattleMechanicDependencies.MovementMacro, BattleMechanicDependencies.BeforeMovementMacro.Key + ".Step");
        Link(registration, BattleMechanicDependencies.CollisionsMacro, BattleMechanicDependencies.MovementMacro.Key + ".Step");
        Link(registration, BattleMechanicDependencies.AfterCollisionsMacro, BattleMechanicDependencies.CollisionsMacro.Key + ".Step");
        registration.RegisterMacroStep(BattleMechanicDependencies.Tick, "Plugins.Battle.ResolveOutcome", (services, args) =>
            new CallbackCommand(() =>
            {
                var progress = Observe(services, (IReadOnlyCollection<IGameItem>)args[0]);
                if (!progress.Current.IsFinished && Rounds(services).IsOpen)
                    services.Resolve<ICommand>(BattleMechanicDependencies.ResolveDraw).Execute();
                ReportCompletion(services, progress.Current);
            }), BattleMechanicDependencies.AfterCollisionsMacro.Key + ".Step", null);
        registration.RegisterCommand(BattleMechanicDependencies.Draw, (services, _) =>
            new CallbackCommand(services.Resolve<RuleDrivenBattleProgress>(Progress.Key).Draw));
        registration.RunTick(BattleMechanicDependencies.Tick, services =>
            [services.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage).GetSnapshot()],
            services => !services.Resolve<RuleDrivenBattleProgress>(Progress.Key).Current.IsFinished);
    }

    private static void ReportCompletion(IGamePluginServices services, BattleProgress progress)
    {
        if (!progress.IsFinished) return;
        services.Resolve<ICommand>(GameTickDependencies.Stop).Execute();
        BattleExecution.Current().Complete(services.Resolve<IManagedGameHost>(GamePluginDependencies.Host),
            BattleOutcome.From(progress, failed: false));
    }

    private static RuleDrivenBattleProgress CreateProgress(IGamePluginServices services)
    {
        var participants = services.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants);
        if (participants.Count != 2) throw new ArgumentException("Battle rules require two participants.");
        var tracker = ScopeExecution.TryResolve<IRestorableBattleProgressTracker>(VictoryDependencies.Tracker.Key, out var selected)
            ? selected : new BattleProgressTracker(participants, null);
        return new RuleDrivenBattleProgress(tracker);
    }

    private static BattleClock Clock(IGamePluginServices services) =>
        (BattleClock)services.Resolve<IBattleElapsed>(BattleMechanicDependencies.Clock.Key);

    private static BattleRounds Rounds(IGamePluginServices services) => services.Resolve<BattleRounds>(RoundState.Key);

    private static RuleDrivenBattleProgress Observe(IGamePluginServices services, IReadOnlyCollection<IGameItem> items)
    {
        var progress = services.Resolve<RuleDrivenBattleProgress>(Progress.Key);
        var started = progress.Current.HasStarted;
        progress.Observe(items.Where(services.Resolve<IBattleShipClassifier>(Ships.Key).IsShip));
        if (!started && progress.Current.HasStarted) Clock(services).Start();
        return progress;
    }

    private static void Execute(IGamePluginServices services, GamePluginMacro macro, object[] args)
    {
        if (services.Resolve<RuleDrivenBattleProgress>(Progress.Key).Current is { HasStarted: true, IsFinished: false })
            services.Resolve<ICommand>(macro.Key, args).Execute();
    }

    private static void Link(IGamePluginRegistration registration, GamePluginMacro macro, string after) =>
        registration.RegisterMacroStep(BattleMechanicDependencies.Tick, macro.Key + ".Step", (services, args) =>
            new CallbackCommand(() =>
            {
                if (Rounds(services).IsOpen) Execute(services, macro, args);
            }), after, null);
}
