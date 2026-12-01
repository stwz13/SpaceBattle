using App;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public sealed class StartingFleetParameter(StartingFleetCatalog catalog) : IRosterGameRuleParameter, IStartingGameRuleParameter
{
    private readonly StartingFleetCatalog _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    public string Name => "Fleet.Starting";

    public void Validate(JsonElement value) => _ = _catalog.Read(value);

    public void ValidateRoster(JsonElement value, IReadOnlyList<string> participants) => ReadForRoster(value, participants);

    public void Install(JsonElement value)
    {
        var selection = _catalog.Read(value);
        foreach (var (kind, properties) in _catalog.Schemas(selection))
            new RegisterIoCDependencyItemKind(kind, properties).Execute();
        IoCRegistrar.Register(MessageDependencies.CommandKey(ItemDependencies.CreateCommandKey), args => args is [IMessage]
            ? new RejectStartingFleetCreationCommand() : throw new ArgumentException("The command requires a message."));
    }

    public void Initialize(JsonElement value, IReadOnlyList<string> participants)
    {
        var selection = ReadForRoster(value, participants);
        var codec = Ioc.Resolve<IValueCodec>(SerializationDependencies.Codec);
        var creator = Ioc.Resolve<IItemCreator>(ItemDependencies.Creator);
        new CreateStartingFleetsCommand(creator, new StartingFleetPlan(_catalog, codec).Build(selection, participants)).Execute();
    }

    private StartingFleetCatalog.Selection ReadForRoster(JsonElement value, IReadOnlyList<string> participants)
    {
        ArgumentNullException.ThrowIfNull(participants);
        var settings = _catalog.Read(value);
        if (!participants.ToHashSet(StringComparer.Ordinal).SetEquals(settings.Fleets.Keys))
            throw new ArgumentException("Starting fleets must match the lobby participants.");
        return settings;
    }
}

internal sealed class StartingFleetPlan(StartingFleetCatalog catalog, IValueCodec values)
{
    public IReadOnlyList<StartingFleetItem> Build(StartingFleetCatalog.Selection selection, IReadOnlyList<string> roster) =>
        roster.SelectMany((player, seat) => selection.Fleets[player]
            .Select((name, slot) => BuildItem(selection, name, player, seat, slot))).ToArray();

    private StartingFleetItem BuildItem(StartingFleetCatalog.Selection selection, string name, string player, int seat, int slot)
    {
        var template = catalog.Find(name);
        var properties = template.Properties.ToDictionary(pair => pair.Key, pair => values.Decode(JsonNode.Parse(pair.Value.GetRawText())!),
            StringComparer.Ordinal);
        if (selection.Initial?.TryGetValue(name, out var overrides) == true)
            foreach (var (key, value) in overrides) properties[key] = value;
        var spawn = catalog.Seat(seat);
        properties.Add(StartingFleetCatalog.Owner, player);
        properties.Add(StartingFleetCatalog.Position, new Vector(spawn.X, checked((int)(spawn.Y + (long)slot * spawn.Step))));
        properties.Add(StartingFleetCatalog.Direction, new Angle(spawn.Direction));
        properties.Add(StartingFleetCatalog.Destroyed, false);
        return new StartingFleetItem(template.Kind, $"fleet-{seat + 1}-{slot + 1}", properties);
    }
}
