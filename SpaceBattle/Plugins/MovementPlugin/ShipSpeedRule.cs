using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed class ShipSpeedRule : GameObjectRuleParameter<int>
{
    internal static RuleParameterSchema Schema { get; } = RuleParameterSchema.Integer("Скорость корабля", minimum: 0)
        with { Unit = "клеток за шаг", Description = "При пустом поле действует скорость из свойств корабля." };

    public ShipSpeedRule() : base("Ship.Speed", "Ship", ReadSpeed, [Velocity], legacy: true) { }

    private static GameObjectRuleProperty<int> Velocity { get; } =
        GameObjectRuleProperty<int>.For<IMoving, Vector>(nameof(IMoving.Velocity), (speed, item) =>
            VelocityCalculation.FromSpeedAndDirection(speed, (Angle)item.GetProperty("Direction")));

    private static int ReadSpeed(JsonElement value)
    {
        Schema.Validate(value, "Ship.Speed");
        return value.GetInt32();
    }
}
