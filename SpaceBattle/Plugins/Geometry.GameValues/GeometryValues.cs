using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public sealed class GeometryValues : IGameValueModule
{
    public IEnumerable<Type> Views => [typeof(IMoving), typeof(IRotating)];

    public IEnumerable<IGameObjectRuleValue> RuleValues =>
    [
        GameObjectRuleValue<Angle>.Constant("angleSteps", value => new Angle(value.GetInt32())),
        new GameObjectRuleValue<Vector>("speed", value =>
        {
            var speed = value.GetInt32();
            return item => VelocityCalculation.FromSpeedAndDirection(speed, (Angle)item.GetProperty("Direction"));
        })
    ];

    public void Register(IValueCodecRegistry codecs)
    {
        ArgumentNullException.ThrowIfNull(codecs);
        codecs.Register<Angle>("angle", value => JsonValue.Create(value.Numerator),
            node => new Angle(node.GetValue<int>()));
        codecs.Register<Vector>("vector",
            value => new JsonArray(value.Coordinates.Select(coordinate => (JsonNode?)JsonValue.Create(coordinate)).ToArray()),
            node => new Vector(node.AsArray().Select(coordinate => coordinate!.GetValue<int>()).ToArray()));
    }
}
