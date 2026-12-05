namespace SpaceBattle.Lib;

public class CreateItemMessageCommand : ICommand
{
    private readonly Func<GameItemInput> _read;
    private readonly Func<GameItemInput, IEnumerable<KeyValuePair<string, object>>> _decode;
    private readonly IItemCreator _creator;

    public CreateItemMessageCommand(IMessage message, IValueCodec codec, IItemCreator creator)
        : this(message, codec, creator, GameInputFacade.Default) { }

    public CreateItemMessageCommand(IMessage message, IValueCodec codec, IItemCreator creator, IGameInputFacade input)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(codec);
        ArgumentNullException.ThrowIfNull(creator);
        ArgumentNullException.ThrowIfNull(input);
        _read = () => input.ReadItem(message.Args.GetRawText());
        _decode = item => GameInputCompatibility.DecodeProperties(item, codec);
        _creator = creator;
    }

    public Func<string, bool> CanCreateKind { get; init; } = _ => true;

    public void Execute()
    {
        var item = _read();
        if (!CanCreateKind(item.Kind))
            throw new UnauthorizedAccessException($"A player cannot create items of kind '{item.Kind}'.");
        new CreateItemCommand(_creator, item.Kind, item.Id, _decode(item)).Execute();
    }
}
