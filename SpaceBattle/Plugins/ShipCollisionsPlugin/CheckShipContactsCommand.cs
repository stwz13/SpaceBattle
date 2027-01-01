using Platform.Runtime;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class CheckShipContactsCommand : ICommand
{
    private readonly WorldCollisionFrame _frame;
    private readonly IBattleShipClassifier _ships;
    private readonly IFrameCollisionDetector _detector;
    private readonly Func<IGameItem, IGameItem, ICommand> _contact;

    public CheckShipContactsCommand(WorldCollisionFrame frame, IBattleShipClassifier ships,
        IFrameCollisionDetector detector, Func<IGameItem, IGameItem, ICommand> contact)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(ships);
        ArgumentNullException.ThrowIfNull(detector);
        ArgumentNullException.ThrowIfNull(contact);
        _frame = frame;
        _ships = ships;
        _detector = detector;
        _contact = contact;
    }

    public void Execute()
    {
        var ships = _frame.Items.Where(_ships.IsShip).Where(IsActive).ToArray();
        var moving = ships.Where(HasMoved).ToHashSet<IGameItem>(ReferenceEqualityComparer.Instance);
        var order = ships.OrderByDescending(moving.Contains)
            .ThenBy(item => (string)item.GetProperty(SerializationDependencies.IdProperty), StringComparer.Ordinal)
            .Select((item, index) => (item, index))
            .ToDictionary(entry => entry.item, entry => entry.index, (IEqualityComparer<IGameItem>)ReferenceEqualityComparer.Instance);

        // Orient the pair before running the detector, then fix the order before any reaction mutates the frame's items.
        var contacts = _detector.FindContacts(_frame, moving.Contains, order.ContainsKey,
                (source, target) => order[source] < order[target])
            .OrderBy(contact => contact.Time)
            .ThenBy(contact => order[contact.Source])
            .ThenBy(contact => order[contact.Target])
            .DistinctBy(contact => (order[contact.Source], order[contact.Target]))
            .ToArray();

        foreach (var contact in contacts)
            if (IsActive(contact.Source) && IsActive(contact.Target))
                _contact(contact.Source, contact.Target).Execute();
    }

    private bool HasMoved(IGameItem item) =>
        _frame.TryGetMovement(item, out var path) && path != path.AtEnd();

    private static bool IsActive(IGameItem item) => !BattleItemProperties.IsDestroyed(item);
}
