using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed class ProjectileSettingsRule : GameObjectRuleParameter<ProjectileSettingsRule.Settings>
{
    internal static RuleParameterSchema Schema { get; } = RuleParameterSchema.Object("Снаряды",
        new Dictionary<string, RuleParameterSchema>
        {
            ["speed"] = RuleParameterSchema.Integer("Скорость снаряда", minimum: 0) with { Required = true, Unit = "клеток за шаг" },
            ["damage"] = RuleParameterSchema.Integer("Урон снаряда", minimum: 0) with { Required = true, Unit = "HP" }
        }) with { Description = "Для переопределения укажите оба поля. Без переопределения действуют свойства корабля." };

    public sealed record Settings(int Speed, int Damage);

    public ProjectileSettingsRule() : base("Shooting.Projectile", string.Empty, Read, [
        GameObjectRuleProperty<Settings>.For<IShooting, int>(nameof(IShooting.ProjectileSpeed), (settings, _) => settings.Speed),
        GameObjectRuleProperty<Settings>.For<IShooting, int>(nameof(IShooting.ProjectileDamage), (settings, _) => settings.Damage)
    ], legacy: true) { }

    private static Settings Read(JsonElement value)
    {
        Schema.Validate(value, "Shooting.Projectile");
        return new Settings(value.GetProperty("speed").GetInt32(), value.GetProperty("damage").GetInt32());
    }

}
