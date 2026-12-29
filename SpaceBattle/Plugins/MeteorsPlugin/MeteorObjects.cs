using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal sealed class MeteorObjects(MeteorSpawnPolicy policy, IGameItemStorage storage,
    Action<string, IReadOnlyDictionary<string, object>> create, Func<string> nextId) : IMeteorObjects
{
    private readonly MeteorSpawnPolicy _policy = policy ?? throw new ArgumentNullException(nameof(policy));
    private readonly IGameItemStorage _storage = storage ?? throw new ArgumentNullException(nameof(storage));
    private readonly Action<string, IReadOnlyDictionary<string, object>> _create = create ?? throw new ArgumentNullException(nameof(create));

    private readonly Func<string> _nextId = nextId ?? throw new ArgumentNullException(nameof(nextId));

    public void Spawn(long timestamp, long index)
    {
        var region = _policy.Region;
        var fromLeft = index % 2 == 0;
        var x = fromLeft ? region.LeftX : region.RightX;
        var lanes = (long)region.MaxY - region.MinY + 1;
        var y = (int)(region.MinY + index % lanes);
        _create(_nextId(), new Dictionary<string, object>
        {
            [nameof(IMoving.Position)] = new Vector(x, y),
            [nameof(IMoving.Velocity)] = new Vector(fromLeft ? _policy.Speed : -_policy.Speed, 0),
            [nameof(IRotating.Direction)] = new Angle(fromLeft ? 0 : Angle.Denominator / 2),
            [nameof(IDestructible.Destroyed)] = false,
            [Meteor.SpawnX] = x,
            [Meteor.SpawnTicks] = timestamp,
        });
    }

    public void Remove(IGameItem item)
    {
        item.SetProperty(nameof(IDestructible.Destroyed), true);
        _storage.Remove((string)item.GetProperty(SerializationDependencies.IdProperty));
    }
}
