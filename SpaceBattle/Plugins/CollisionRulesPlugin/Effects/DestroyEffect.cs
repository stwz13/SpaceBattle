using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed record DestroyEffect() : CollisionEffectFactory("Destroy", new { }, Prepare)
{
    private static CollisionEffect Prepare(JsonElement options)
    {
        if (options.ValueKind != JsonValueKind.Undefined && (options.ValueKind != JsonValueKind.Object || options.EnumerateObject().Any()))
            throw new ArgumentException("Destroy accepts no parameters.");
        return (services, contact) => CollisionRules.Destroy(services, contact.First);
    }
}
