using Platform.Runtime;

namespace SpaceBattle.Lib;

internal sealed class ProcessContacts : ICommand
{
    private readonly WorldCollisionFrame _frame;
    private readonly IFrameCollisionDetector _detector;
    private readonly ICollisionReaction? _profile;
    private readonly ContactPolicy[] _policies;
    private readonly IGamePluginServices _services;

    public ProcessContacts(WorldCollisionFrame frame, IFrameCollisionDetector detector,
        IGamePluginServices services, ContactPolicy[] policies, ICollisionReaction? profile)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(detector);
        ArgumentNullException.ThrowIfNull(policies);
        ArgumentNullException.ThrowIfNull(services);
        _frame = frame;
        _detector = detector;
        _profile = profile;
        _policies = policies;
        _services = services;
    }

    public void Execute()
    {
        var items = _frame.Items.Where(Active)
            .Where(item => _frame.TryGetMovement(item, out _) ||
                BattleItemProperties.Read<Vector>(item, nameof(IMoving.Position)) is { Dim: 2 })
            .OrderBy(item => BattleItemProperties.Read<string>(item, SerializationDependencies.IdProperty), StringComparer.Ordinal)
            .Select((item, index) => new Participant(item, index, _frame.PathFor(item),
                _policies.SingleOrDefault(policy => policy.Owns(item))))
            .ToDictionary(entry => entry.Item, (IEqualityComparer<IGameItem>)ReferenceEqualityComparer.Instance);

        bool Candidate(IGameItem first, IGameItem second) =>
            items[first].Index < items[second].Index && (items[first].Moves || items[second].Moves);

        var contacts = _detector.FindContacts(_frame, items.ContainsKey, items.ContainsKey, Candidate)
            .OrderBy(pair => pair.Time)
            .ThenBy(pair => items[pair.Source].Index)
            .ThenBy(pair => items[pair.Target].Index)
            .DistinctBy(pair => (items[pair.Source].Index, items[pair.Target].Index))
            .ToArray();

        foreach (var pair in contacts)
        {
            var first = items[pair.Source];
            var second = items[pair.Target];
            if (first.Allows(second.Item) && second.Allows(first.Item))
                Process(first, second, pair.Time);
        }
    }

    private void Process(Participant first, Participant second, decimal time)
    {
        var context = new CollisionContext(first.Item, second.Item, first.Path, second.Path, time);
        var applied = false;
        _services.ExecuteAction(() =>
        {
            var command = _profile?.Select(_services, context)
                ?? first.DefaultFor(second.Item) ?? second.DefaultFor(first.Item);
            if (command is null) return;
            command.Execute();
            applied = true;
        });
        if (!applied) return;
        first.Policy?.Retire(first.Item);
        second.Policy?.Retire(second.Item);
    }

    private static bool Active(IGameItem item) => !BattleItemProperties.IsDestroyed(item);

    private sealed record Participant(IGameItem Item, int Index, MovementSegment Path, ContactPolicy? Policy)
    {
        public bool Moves => Path != Path.AtEnd();

        public ICommand? DefaultFor(IGameItem other) =>
            Policy?.DefaultTarget(other) == true ? Policy.Standard(Item, other) : null;

        public bool Allows(IGameItem other) => Active(Item) &&
            (Policy is null || Policy.IsActive(Item) && Policy.Allows(Item, other));
    }
}
