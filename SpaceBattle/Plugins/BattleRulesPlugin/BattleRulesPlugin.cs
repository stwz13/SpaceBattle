using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class BattleRulesPlugin : IGamePlugin
{
    private static readonly GamePluginService<RuleDrivenBattleProgress> Progress =
        GamePluginService<RuleDrivenBattleProgress>.Declare("Plugins.Battle.Progress");
    private static readonly GamePluginService<IBattleShipClassifier> Ships = new(BattleMechanicDependencies.Ships);
    private static readonly GamePluginService<Func<BattleProgress?>> CurrentProgress = new("Battle.Progress");
    private static readonly GamePluginService<Func<BattleOutcome?>> CurrentOutcome = new("Battle.Outcome");

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterItemKind(new GamePluginItemKind("Ship", ["Owner"], serverManaged: false));
        registration.RegisterService(Ships, _ => new BattleShipKindClassifier(["Ship", "Tanker"]));
        registration.RegisterService(Progress, CreateProgress);
        registration.RegisterInitialization(services => services.Resolve<RuleDrivenBattleProgress>(Progress.Key));
        registration.RegisterService(CurrentProgress, services => () => services.Resolve<RuleDrivenBattleProgress>(Progress.Key).Current);
        registration.RegisterService(CurrentOutcome, services => () =>
        {
            var progress = services.Resolve<RuleDrivenBattleProgress>(Progress.Key).Current;
            return BattleOutcome.From(progress, failed: false);
        });
        registration.RegisterService(BattleMechanicDependencies.Clock, _ => new BattleClock(TimeProvider.System, TimeSpan.Zero));
        registration.RegisterLifecycle(services =>
        {
            var clock = (BattleClock)services.Resolve<IBattleElapsed>(BattleMechanicDependencies.Clock.Key);
            return new GameActivation(clock.Start, clock.Pause);
        });
        registration.RegisterSnapshotSection("battleClock",
            services => JsonValue.Create(services.Resolve<IBattleElapsed>(BattleMechanicDependencies.Clock.Key).Elapsed),
            (services, data) => ((BattleClock)services.Resolve<IBattleElapsed>(BattleMechanicDependencies.Clock.Key))
                .Restore(data.Deserialize<TimeSpan>()));
        registration.RegisterSnapshotSection("battleProgress",
            services => JsonSerializer.SerializeToNode(services.Resolve<RuleDrivenBattleProgress>(Progress.Key).Current),
            (services, data) => services.Resolve<RuleDrivenBattleProgress>(Progress.Key).Restore(data.Deserialize<BattleProgress>()!));

        registration.RegisterMacro(BattleMechanicDependencies.Tick);
        registration.RegisterMacro(BattleMechanicDependencies.BeforeMovementMacro);
        registration.RegisterMacro(BattleMechanicDependencies.MovementMacro);
        registration.RegisterMacro(BattleMechanicDependencies.CollisionsMacro);
        registration.RegisterMacro(BattleMechanicDependencies.AfterCollisionsMacro);
        registration.RegisterMacro(BattleMechanicDependencies.ResolveDrawMacro);
        registration.RegisterMacroStep(BattleMechanicDependencies.Tick, "Plugins.Battle.BeforeMovement", (services, args) =>
            new CallbackCommand(() =>
            {
                Observe(services, (IReadOnlyCollection<IGameItem>)args[0]);
                Execute(services, BattleMechanicDependencies.BeforeMovementMacro, args);
            }));
        Link(registration, BattleMechanicDependencies.MovementMacro, "Plugins.Battle.BeforeMovement");
        Link(registration, BattleMechanicDependencies.CollisionsMacro, BattleMechanicDependencies.MovementMacro.Key + ".Step");
        Link(registration, BattleMechanicDependencies.AfterCollisionsMacro, BattleMechanicDependencies.CollisionsMacro.Key + ".Step");
        registration.RegisterMacroStep(BattleMechanicDependencies.Tick, "Plugins.Battle.ResolveOutcome", (services, args) =>
            new CallbackCommand(() =>
            {
                var progress = Observe(services, (IReadOnlyCollection<IGameItem>)args[0]);
                if (!progress.Current.IsFinished)
                    services.Resolve<ICommand>(BattleMechanicDependencies.ResolveDraw).Execute();
                if (progress.Current.IsFinished)
                {
                    services.Resolve<ICommand>(GameTickDependencies.Stop).Execute();
                    services.Resolve<IBattleExecutionPolicy>(BattleExecution.Policy).Complete(
                        services.Resolve<IManagedGameHost>(GamePluginDependencies.Host), BattleOutcome.From(progress.Current, failed: false));
                }
            }), BattleMechanicDependencies.AfterCollisionsMacro.Key + ".Step", null);
        registration.RegisterCommand(BattleMechanicDependencies.Draw, (services, _) =>
            new CallbackCommand(services.Resolve<RuleDrivenBattleProgress>(Progress.Key).Draw));
        registration.RunTick(BattleMechanicDependencies.Tick, services =>
            [services.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage).GetSnapshot()],
            services => !services.Resolve<RuleDrivenBattleProgress>(Progress.Key).Current.IsFinished);
    }

    private static RuleDrivenBattleProgress CreateProgress(IGamePluginServices services)
    {
        var participants = services.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants);
        if (participants.Count != 2) throw new ArgumentException("Battle rules require two participants.");
        return new RuleDrivenBattleProgress(new BattleProgressTracker(participants, null));
    }

    private static RuleDrivenBattleProgress Observe(IGamePluginServices services, IReadOnlyCollection<IGameItem> items)
    {
        var progress = services.Resolve<RuleDrivenBattleProgress>(Progress.Key);
        progress.Observe(items.Where(services.Resolve<IBattleShipClassifier>(Ships.Key).IsShip));
        return progress;
    }

    private static void Execute(IGamePluginServices services, GamePluginMacro macro, object[] args)
    {
        if (services.Resolve<RuleDrivenBattleProgress>(Progress.Key).Current is { HasStarted: true, IsFinished: false })
            services.Resolve<ICommand>(macro.Key, args).Execute();
    }

    private static void Link(IGamePluginRegistration registration, GamePluginMacro macro, string after) =>
        registration.RegisterMacroStep(BattleMechanicDependencies.Tick, macro.Key + ".Step", (services, args) =>
            new CallbackCommand(() => Execute(services, macro, args)), after, null);
}
