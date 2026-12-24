using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class AutomaticProgramBattleMechanic(Func<IPlayerProgramStore, IProgramOrderSession> bind,
    TimeProvider clock, TimeSpan interval, Action<string, Exception> report, Action onActivated, IOrderSourceFactory sources,
    IProgramOrderMapper mapper, ProgramSourcesRule? assignments = null) : IGamePlugin
{
    private readonly ProgramSourcesRule _assignments = assignments ?? new ProgramSourcesRule(false);
    internal const string Package = "automatic-program-battle-v1";
    internal static readonly GamePluginService<AutomaticProgramBattle> Battle =
        GamePluginService<AutomaticProgramBattle>.Declare("Plugins.AutomaticPrograms.Battle");
    private static readonly GamePluginService<SessionAutomaticProgramBattle> SessionBattle =
        GamePluginService<SessionAutomaticProgramBattle>.Declare("Plugins.AutomaticPrograms.SessionBattle");
    internal static readonly GamePluginService<HumanRoundOrders> HumanOrders =
        GamePluginService<HumanRoundOrders>.Declare("Plugins.AutomaticPrograms.HumanOrders");

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RequireGameStart();
        registration.RequireDependency(BattleRoundDependencies.Control);
        registration.RegisterService(BattleRoundDependencies.TurnDriven, _ => () => true);
        registration.RegisterInitialization(_ =>
        {
            if (!AutomaticProgramBattleRule.IsEnabled(RegisterIoCDependencyGamePlugins.ReadConfiguration().Rules))
                throw new InvalidOperationException("Для пакета automatic-program-battle-v1 задайте Programs.Automatic: true.");
        });
        registration.RegisterFrom(Battle, SessionBattle, session => session.Battle);
        registration.RegisterService(HumanOrders, _ => new HumanRoundOrders(
            ProgramSourcesRule.Humans(RegisterIoCDependencyGamePlugins.ReadConfiguration().Rules)));
        registration.RegisterService(SessionBattle, services =>
        {
            var gameId = services.Resolve<string>(GamePluginDependencies.GameId);
            var players = services.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants);
            var store = new MemoryPlayerProgramStore();
            var external = _assignments.External(RegisterIoCDependencyGamePlugins.ReadConfiguration().Rules);
            var sessions = bind(store);
            var dispatcher = new RoundProgramOrderDispatcher(services.Resolve<IMessageInterpreter>(MessagePipelineDependencies.Interpreter), mapper);
            var battle = new AutomaticProgramBattle(gameId, players, store,
                new SessionAutomaticProgramOrders(sessions, dispatcher, report), report,
                services.Resolve<IBattleRoundControl>(BattleRoundDependencies.Control.Key),
                services.Resolve<IHumanRoundOrders>(HumanOrders.Key), sources, external);
            return new SessionAutomaticProgramBattle(battle, sessions, gameId, clock, interval, report);
        });
        registration.RegisterLifecycle(services =>
        {
            onActivated();
            return services.Resolve<SessionAutomaticProgramBattle>(SessionBattle.Key);
        });
        registration.RegisterMacroStep(BattleRoundDependencies.Orders, "Plugins.AutomaticPrograms.Tick",
            (services, _) => new CallbackCommand(services.Resolve<SessionAutomaticProgramBattle>(SessionBattle.Key).Tick));
        registration.RegisterSnapshotSection(AutomaticProgramBattleRule.Parameter,
            services => JsonSerializer.SerializeToNode(services.Resolve<AutomaticProgramBattle>(Battle.Key).SavePrograms(), JsonSerializerOptions.Web),
            (services, node) => services.Resolve<AutomaticProgramBattle>(Battle.Key).RestorePrograms(
                node.Deserialize<Dictionary<string, PlayerProgram>>(JsonSerializerOptions.Web)
                ?? throw new FormatException("Expected programs in the automatic battle snapshot.")));
    }
}
