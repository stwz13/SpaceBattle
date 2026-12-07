using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal sealed class MeteorField(MeteorSpawnPolicy policy, IMeteorObjects objects, IMeteorMotion motion,
    IBattleShipClassifier ships, IProjectileCollisionDetector detector, MeteorFieldSnapshot? restored,
    TimeSpan elapsedAtActivation, bool roundBased)
{
    private readonly MeteorSpawnPolicy _policy = policy ?? throw new ArgumentNullException(nameof(policy));
    private readonly IMeteorObjects _objects = objects ?? throw new ArgumentNullException(nameof(objects));
    private readonly IMeteorMotion _motion = motion ?? throw new ArgumentNullException(nameof(motion));
    private readonly IBattleShipClassifier _ships = ships ?? throw new ArgumentNullException(nameof(ships));
    private readonly IProjectileCollisionDetector _detector = detector ?? throw new ArgumentNullException(nameof(detector));
    private TimeSpan _nextSpawn = restored?.NextSpawn ?? elapsedAtActivation + policy.Interval;
    private long _spawnIndex = restored?.SpawnIndex ?? 0;

    public MeteorField(MeteorSpawnPolicy policy, IMeteorObjects objects, IMeteorMotion motion, IBattleShipClassifier ships,
        IProjectileCollisionDetector detector, MeteorFieldSnapshot? restored, TimeSpan elapsedAtActivation)
        : this(policy, objects, motion, ships, detector, restored, elapsedAtActivation, false) { }

    public void Prepare(IReadOnlyCollection<IGameItem> items, TimeSpan elapsed)
    {
        var active = items.Where(Meteor.IsActive).ToArray();
        foreach (var item in active) _motion.Move(item, elapsed);
        if (elapsed < _nextSpawn) return;
        _nextSpawn = elapsed + _policy.Interval;
        if (active.Length < _policy.MaxActive) _objects.Spawn(elapsed, _spawnIndex++);
    }

    public void Collide(WorldCollisionFrame frame)
    {
        var candidates = frame.Items.Where(item => _ships.IsShip(item) && !Meteor.IsMeteor(item))
            .Where(item => frame.TryGetMovement(item, out _) || BattleItemProperties.Read<Vector>(item, "Position") is { Dim: 2 })
            .ToArray();
        foreach (var meteor in frame.Items.Where(Meteor.IsActive))
        {
            var target = _detector.FirstHit(meteor, frame.PathFor(meteor), candidates.Where(item => !BattleItemProperties.IsDestroyed(item))
                .Select(item => (item, frame.PathFor(item))));
            if (target is null) continue;
            target.SetProperty(nameof(IDestructible.Destroyed), true);
            _objects.Remove(meteor);
        }
    }

    public void Complete(IReadOnlyCollection<IGameItem> items)
    {
        foreach (var meteor in items.Where(Meteor.IsActive).Where(_motion.HasExited)) _objects.Remove(meteor);
    }

    public MeteorFieldSnapshot Save() => new(_nextSpawn, _spawnIndex, roundBased);

    public void Restore(MeteorFieldSnapshot restored)
    {
        _nextSpawn = restored.RoundBased == roundBased ? restored.NextSpawn : elapsedAtActivation + _policy.Interval;
        _spawnIndex = restored.SpawnIndex;
    }
}
