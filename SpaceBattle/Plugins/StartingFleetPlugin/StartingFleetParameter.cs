using App;
using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed class StartingFleetParameter : IRosterGameRuleParameter, IStartingGameRuleParameter
{
    private readonly IStartingFleetPlanner _planner;

    public StartingFleetParameter(StartingFleetCatalog catalog) : this(new StartingFleetPlanner(catalog)) { }

    private StartingFleetParameter(IStartingFleetPlanner planner) =>
        _planner = planner ?? throw new ArgumentNullException(nameof(planner));

    public static StartingFleetParameter FromPlanner(IStartingFleetPlanner planner) => new(planner);

    public string Name => "Fleet.Starting";

    public void Validate(JsonElement value) => _planner.Validate(value);

    public void ValidateRoster(JsonElement value, IReadOnlyList<string> participants) => _planner.ValidateRoster(value, participants);

    public void Install(JsonElement value)
    {
        foreach (var (kind, properties) in _planner.Schemas(value))
            new RegisterIoCDependencyItemKind(kind, properties).Execute();
        IoCRegistrar.Register(MessageDependencies.CommandKey(ItemDependencies.CreateCommandKey), args => args is [IMessage]
            ? new RejectStartingFleetCreationCommand() : throw new ArgumentException("The command requires a message."));
    }

    public void Initialize(JsonElement value, IReadOnlyList<string> participants)
    {
        var codec = Ioc.Resolve<IValueCodec>(SerializationDependencies.Codec);
        var items = _planner.Build(value, participants, codec);
        var creator = Ioc.Resolve<IItemCreator>(ItemDependencies.Creator);
        new CreateStartingFleetsCommand(creator, items).Execute();
    }
}
