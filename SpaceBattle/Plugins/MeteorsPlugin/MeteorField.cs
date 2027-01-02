using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal sealed class MeteorField(MeteorSpawnPolicy policy, IMeteorObjects objects, IMeteorMotion motion,
    IMeteorSchedule schedule)
{
    private readonly MeteorSpawnPolicy _policy = policy ?? throw new ArgumentNullException(nameof(policy));
    private readonly IMeteorObjects _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly IMeteorMotion _motion = motion ?? throw new ArgumentNullException(nameof(motion));
    private readonly IMeteorSchedule _schedule = schedule ?? throw new ArgumentNullException(nameof(schedule));
    private long? _nextSpawn;
    private long _spawnIndex;

    public void Activate() => _nextSpawn ??= _schedule.NextAfter(_schedule.Now);

    public void Prepare(IReadOnlyCollection<IGameItem> items)
    {
        var current = _schedule.Now;
        var active = items.Where(Meteor.IsActive).ToArray();
        foreach (var item in active) _motion.Move(item, current);
        if (current < (_nextSpawn ??= _schedule.NextAfter(current))) return;
        _nextSpawn = _schedule.NextAfter(current);
        if (active.Length < _policy.MaxActive) _objects.Spawn(current, _spawnIndex++);
    }

    public void Retire(IGameItem item) => _objects.Remove(item);

    public void Complete(IReadOnlyCollection<IGameItem> items)
    {
        foreach (var meteor in items.Where(Meteor.IsActive).Where(_motion.HasExited)) _objects.Remove(meteor);
    }

    public MeteorFieldSnapshot Save() => _schedule.Save(_nextSpawn ?? _schedule.NextAfter(_schedule.Now), _spawnIndex);

    public void Restore(MeteorFieldSnapshot restored)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(restored.SpawnIndex);
        _nextSpawn = _schedule.ReadNext(restored);
        _spawnIndex = restored.SpawnIndex;
    }
}
