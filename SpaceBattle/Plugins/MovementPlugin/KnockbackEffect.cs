using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed record KnockbackEffect() : CollisionEffectFactory("Knockback", new { strength = 1 }, Prepare)
{
    private static CollisionEffect Prepare(JsonElement options)
    {
        var strength = CollisionRules.Positive(options, "strength");
        return (services, contact) =>
        {
            if (BattleItemProperties.Read<Vector>(contact.First, nameof(IMoving.Position)) is not { Dim: 2 })
                return new MacroCommand([]);
            return new MoveCommand(new KnockbackMovingAdapter(contact.First, Offset(contact, strength), services.Undo));
        };
    }

    private static Vector Offset(CollisionContext contact, int strength)
    {
        var a = contact.FirstPath;
        var b = contact.SecondPath;
        var x = (decimal)a.StartX - b.StartX + (a.DeltaX - b.DeltaX) * contact.Time;
        var y = (decimal)a.StartY - b.StartY + (a.DeltaY - b.DeltaY) * contact.Time;
        // At coincident centres use the incoming relative trajectory.
        if (x == 0 && y == 0)
        {
            x = b.DeltaX - a.DeltaX;
            y = b.DeltaY - a.DeltaY;
        }
        var length = Math.Sqrt((double)(x * x + y * y));
        if (length == 0) return new Vector(0, 0);
        int Project(decimal axis) => (int)Math.Round((double)axis / length * strength, MidpointRounding.AwayFromZero);
        return new Vector(Project(x), Project(y));
    }
}
