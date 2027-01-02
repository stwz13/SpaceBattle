using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed record DamageEffect() : CollisionEffectFactory("Damage", new { amount = 1 }, Prepare)
{
    private static CollisionEffect Prepare(System.Text.Json.JsonElement options)
    {
        var amount = CollisionRules.Positive(options, "amount");
        return (services, contact) =>
        {
            if (BattleItemProperties.Read(contact.First, nameof(IDamageTarget.Health)) is not int)
                return new MacroCommand([]);
            var source = new GameItem(new Dictionary<string, object> { [nameof(IDamageSource.Damage)] = amount });
            return CollisionRules.Hit(services, source, contact.First);
        };
    }
}
