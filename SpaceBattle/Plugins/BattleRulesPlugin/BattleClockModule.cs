using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class BattleClockModule(TimeProvider time)
{
    private static readonly GamePluginService<IBattleClock> Control =
        GamePluginService<IBattleClock>.Declare("Plugins.Battle.ClockControl");
    private readonly TimeProvider _time = time ?? throw new ArgumentNullException(nameof(time));

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterService(Control, _ => new BattleClock(_time, TimeSpan.Zero));
        registration.RegisterService(BattleMechanicDependencies.Clock, Clock);
        registration.RegisterLifecycle(services =>
        {
            var clock = Clock(services);
            return new GameActivation(() =>
            {
                if (services.Resolve<Func<BattleOutcome?>>(BattleMechanicDependencies.Outcome.Key)()
                    is { HasStarted: true, IsFinished: false }) Start(services);
            }, clock.Pause);
        });
        registration.RegisterSnapshotSection("battleClock",
            services => UsesElapsedTime(services) ? JsonValue.Create(Clock(services).Elapsed) : null,
            (services, data) =>
            {
                var elapsed = data.Deserialize<TimeSpan>();
                if (UsesElapsedTime(services)) Clock(services).Restore(elapsed);
            });
    }

    public static void Start(IGamePluginServices services)
    {
        if (UsesElapsedTime(services)) Clock(services).Start();
    }

    private static bool UsesElapsedTime(IGamePluginServices services) =>
        !services.Resolve<IBattleRounds>(BattleRoundDependencies.Rounds.Key).IsTurnDriven;

    private static IBattleClock Clock(IGamePluginServices services) => services.Resolve<IBattleClock>(Control.Key);
}
