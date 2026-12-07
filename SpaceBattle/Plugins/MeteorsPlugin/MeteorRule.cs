using System.Text.Json;
using System.Text.Json.Serialization;
using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal static class MeteorRule
{
    public const string Parameter = "Battle.Meteors";

    public static RuleParameterSchema Schema(MeteorRegion region) => RuleParameterSchema.Object("Метеориты",
        new Dictionary<string, RuleParameterSchema>
        {
            ["intervalRounds"] = RuleParameterSchema.Integer("Интервал появления", minimum: 1) with { Nullable = true, Unit = "раундов" },
            ["intervalSeconds"] = RuleParameterSchema.Integer("Интервал появления", minimum: 1) with
            {
                Nullable = true, Unit = "с", Description = "В пошаговом бою прежний ключ задаёт число раундов."
            },
            ["speed"] = RuleParameterSchema.Integer("Скорость метеорита", minimum: 1) with
            {
                Required = true, Unit = "клеток/раунд или клеток/с",
                Description = "Клетки за раунд в пошаговом бою или при intervalRounds. Клетки в секунду в остальных партиях."
            },
            ["maxActive"] = RuleParameterSchema.Integer("Одновременных метеоритов", minimum: 1, maximum: region.MaxActive)
                with { Required = true }
        }) with { Description = "Укажите скорость, количество и один интервал появления." };

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
    };

    public static MeteorRuleSettings Read(JsonElement value)
    {
        var input = value.Deserialize<MeteorInput>(Json) ?? throw new ArgumentException("Expected meteor settings.");
        if (input.IntervalRounds.HasValue == input.IntervalSeconds.HasValue)
            throw new ArgumentException("Specify intervalRounds or intervalSeconds for meteor spawning.");
        var settings = new MeteorRuleSettings(input.IntervalRounds ?? input.IntervalSeconds!.Value, input.Speed, input.MaxActive)
        {
            RoundBased = input.IntervalRounds.HasValue
        };
        return settings;
    }

    private sealed record MeteorInput(int? IntervalSeconds, int? IntervalRounds, int Speed, int MaxActive);
}
