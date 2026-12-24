using SpaceBattle.Lib;
using App;
using System.Text.Json;

namespace SpaceBattle.Plugins;

internal sealed class AutomaticProgramBattleRule(IPlayerProgramStore uploads)
    : IRosterGameRuleParameter, IStartingGameRuleParameter
{
    private readonly IAutomaticRosterPolicy _roster = new DuelRosterPolicy();

    public AutomaticProgramBattleRule(IPlayerProgramStore uploads, IAutomaticRosterPolicy roster) : this(uploads) =>
        _roster = roster;

    internal const string Parameter = "Programs.Automatic";
    private readonly IPlayerProgramStore _uploads = uploads ?? throw new ArgumentNullException(nameof(uploads));

    public string Name => Parameter;

    public void Validate(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.True)
            throw new ArgumentException("Programs.Automatic must be true.");
    }

    public void ValidateRoster(JsonElement value, IReadOnlyList<string> participants)
    {
        _roster.Validate(participants);
    }

    public void Install(JsonElement value)
    {
        var configuration = RegisterIoCDependencyGamePlugins.ReadConfiguration();
        if (configuration.Rules?.Parameters.ContainsKey("Fleet.Starting") != true)
            throw new InvalidOperationException("Для боя программ задайте стартовые флоты.");
        if (!configuration.Rules.Plugins.Contains(AutomaticProgramBattleMechanic.Package))
            throw new InvalidOperationException("Для боя программ подключите пакет automatic-program-battle-v1.");
        ValidateRoster(value, configuration.Participants);
    }

    public void Initialize(JsonElement value, IReadOnlyList<string> participants)
    {
        var rules = RegisterIoCDependencyGamePlugins.ReadConfiguration().Rules;
        var programs = ProgramSourcesRule.Uploads(rules, participants)
            .ToDictionary(player => player, player => _uploads.Find(player), StringComparer.Ordinal);
        var missing = programs.Where(pair => pair.Value is null).Select(pair => pair.Key).ToArray();
        if (missing.Length > 0) throw new InvalidOperationException($"Загрузите программы игроков: {string.Join(", ", missing)}.");
        Ioc.Resolve<AutomaticProgramBattle>(AutomaticProgramBattleMechanic.Battle.Key).RestorePrograms(
            programs.ToDictionary(pair => pair.Key, pair => pair.Value!, StringComparer.Ordinal));
    }

    public static bool IsEnabled(GameActionRules? rules) =>
        rules?.Parameters.TryGetValue(Parameter, out var setting) == true && setting.ValueKind == JsonValueKind.True;
}
