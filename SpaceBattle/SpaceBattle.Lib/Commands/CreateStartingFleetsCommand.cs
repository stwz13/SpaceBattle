namespace SpaceBattle.Lib;

internal sealed record StartingFleetItem(string Kind, string Id, IReadOnlyDictionary<string, object> Properties);

internal sealed class CreateStartingFleetsCommand(IItemCreator creator, IReadOnlyList<StartingFleetItem> items) : ICommand
{
    private readonly IItemCreator _creator = creator ?? throw new ArgumentNullException(nameof(creator));
    private readonly IReadOnlyList<StartingFleetItem> _items = items ?? throw new ArgumentNullException(nameof(items));

    public void Execute()
    {
        foreach (var item in _items) _creator.Create(item.Kind, item.Id, item.Properties);
    }
}

internal sealed class RejectStartingFleetCreationCommand : ICommand
{
    public void Execute() => throw new UnauthorizedAccessException("The server manages this party's starting fleets.");
}
