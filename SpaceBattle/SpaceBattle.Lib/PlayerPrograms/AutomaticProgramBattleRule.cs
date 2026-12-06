using App;
using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed class AutomaticProgramBattleRule(IPlayerProgramStore uploads, Func<IPlayerProgramStore, IProgramOrderFlow> bind,
    TimeProvider clock, TimeSpan interval, Action<string, Exception> report, Action onActivated)
    : IRosterGameRuleParameter, IStartingGameRuleParameter
{
    internal const string Parameter = "Programs.Automatic";
    internal static readonly GamePluginService<IAutomaticProgramBattleState> Battle = new("Programs.Automatic.Battle");
    private readonly Func<IPlayerProgramStore, IProgramOrderFlow> _bind = bind ?? throw new ArgumentNullException(nameof(bind));
    private readonly IPlayerProgramStore _uploads = uploads ?? throw new ArgumentNullException(nameof(uploads));
    private readonly Action _onActivated = onActivated ?? throw new ArgumentNullException(nameof(onActivated));

    public string Name => Parameter;

    public void Validate(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.True)
            throw new ArgumentException("Programs.Automatic must be true.");
    }

    public void ValidateRoster(JsonElement value, IReadOnlyList<string> participants)
    {
        if (participants.Count != 2) throw new ArgumentException("An automatic battle requires two players.");
    }

    public void Install(JsonElement value)
    {
        var configuration = RegisterIoCDependencyGamePlugins.ReadConfiguration();
        if (configuration.Rules?.Parameters.ContainsKey("Fleet.Starting") != true)
            throw new InvalidOperationException("Для боя программ задайте стартовые флоты.");
        var roster = configuration.Participants;
        ValidateRoster(value, roster);
        var gameId = Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context).Id;
        var store = new MemoryPlayerProgramStore();
        var battle = new AutomaticProgramBattle(gameId, roster, store, _bind(store), clock, interval, report);
        RegisterIoCDependencyGamePlugins.AddBuiltIn(new AutomaticProgramBattleMechanic(
            battle, battle, new CallbackCommand(battle.Tick), _onActivated));
    }

    public void Initialize(JsonElement value, IReadOnlyList<string> participants)
    {
        var programs = participants.ToDictionary(player => player, player => _uploads.Find(player), StringComparer.Ordinal);
        var missing = programs.Where(pair => pair.Value is null).Select(pair => pair.Key).ToArray();
        if (missing.Length > 0) throw new InvalidOperationException($"Загрузите программы игроков: {string.Join(", ", missing)}.");
        Ioc.Resolve<IAutomaticProgramBattleState>(Battle.Key).RestorePrograms(
            programs.ToDictionary(pair => pair.Key, pair => pair.Value!, StringComparer.Ordinal));
    }

    public static bool IsEnabled(GameActionRules? rules) =>
        rules?.Parameters.TryGetValue(Parameter, out var setting) == true && setting.ValueKind == JsonValueKind.True;
}
