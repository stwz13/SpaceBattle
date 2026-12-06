using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class AutomaticProgramBattleMechanic(Func<IPlayerProgramStore, IProgramOrderFlow> bind,
    TimeProvider clock, TimeSpan interval, Action<string, Exception> report, Action onActivated) : IGamePlugin
{
    internal const string Package = "automatic-program-battle-v1";
    internal static readonly GamePluginService<AutomaticProgramBattle> Battle =
        GamePluginService<AutomaticProgramBattle>.Declare("Plugins.AutomaticPrograms.Battle");

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RequireGameStart();
        registration.RegisterInitialization(_ =>
        {
            if (!AutomaticProgramBattleRule.IsEnabled(RegisterIoCDependencyGamePlugins.ReadConfiguration().Rules))
                throw new InvalidOperationException("Для пакета automatic-program-battle-v1 задайте Programs.Automatic: true.");
        });
        registration.RegisterService(Battle, services =>
        {
            var gameId = services.Resolve<string>(GamePluginDependencies.GameId);
            var players = services.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants);
            var store = new MemoryPlayerProgramStore();
            return new AutomaticProgramBattle(gameId, players, store, bind(store), clock, interval, report);
        });
        registration.RegisterLifecycle(services =>
        {
            onActivated();
            return services.Resolve<AutomaticProgramBattle>(Battle.Key);
        });
        registration.RegisterMacroStep(BattleMechanicDependencies.AfterCollisionsMacro, "Plugins.AutomaticPrograms.Tick",
            (services, _) => new CallbackCommand(services.Resolve<AutomaticProgramBattle>(Battle.Key).Tick));
        registration.RegisterSnapshotSection(AutomaticProgramBattleRule.Parameter,
            services => JsonSerializer.SerializeToNode(services.Resolve<AutomaticProgramBattle>(Battle.Key).SavePrograms(), JsonSerializerOptions.Web),
            (services, node) => services.Resolve<AutomaticProgramBattle>(Battle.Key).RestorePrograms(
                node.Deserialize<Dictionary<string, PlayerProgram>>(JsonSerializerOptions.Web)
                ?? throw new FormatException("Expected programs in the automatic battle snapshot.")));
    }
}
