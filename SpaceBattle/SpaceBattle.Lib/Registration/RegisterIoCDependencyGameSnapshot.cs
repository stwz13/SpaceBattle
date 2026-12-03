using System.Text.Json.Nodes;
using App;

namespace SpaceBattle.Lib;

public class RegisterIoCDependencyGameSnapshot : ICommand
{
    public IGameInputFacade Input { get; init; } = GameInputFacade.Default;
    public IGameSnapshotFormatWriter? Writer { get; init; }
    public Func<IReadOnlyList<ICommandSerializer>, ICommandSnapshotCodec>? CommandSnapshotCodecFactory { get; init; }
    private readonly IReadOnlyDictionary<string, string[]>? _optionalProperties;

    public RegisterIoCDependencyGameSnapshot() { }

    public RegisterIoCDependencyGameSnapshot(IReadOnlyDictionary<string, string[]> optionalProperties) =>
        _optionalProperties = optionalProperties ?? throw new ArgumentNullException(nameof(optionalProperties));

    public void Execute()
    {
        var codec = new JsonValueCodec();
        IMessageInterpreter interpreter = new IoCMessageInterpreter();
        var serializers = new List<ICommandSerializer>
        {
            new MessageCommandSerializer(new DelegatingMessageInterpreter(() => interpreter))
        };
        Register(SerializationDependencies.BindMessageInterpreter, args => Checked(args,
            "The snapshot interpreter binding takes no arguments.", (Action<IMessageInterpreter>)(value => interpreter = value)));
        var items = new ItemSerializer(codec, new IoCItemSchema());
        if (_optionalProperties is not null)
            items.Enrich = new OptionalItemSnapshotProperties(codec, _optionalProperties).Apply;
        var commands = CommandSnapshotCodecFactory is { } factory
            ? factory(serializers) : new CommandJsonSerializer(serializers);
        Register(GameInputDependencies.Facade, args => Checked(args, "The input facade takes no arguments.", Input));
        Register(SerializationDependencies.Codec, args => Checked(args, "The value codec takes no arguments.", codec));
        Register(SerializationDependencies.CodecRegistry, args => Checked(args, "The codec registry takes no arguments.", codec));
        Register(SerializationDependencies.CommandSerializers, args => Checked(args, "The command serializers take no arguments.", serializers));
        new RegisterIoCDependencyValueType<int>("int", value => JsonValue.Create(value), node => node.GetValue<int>()).Execute();
        new RegisterIoCDependencyValueType<long>("long", value => JsonValue.Create(value), node => node.GetValue<long>()).Execute();
        new RegisterIoCDependencyValueType<double>("double", value => JsonValue.Create(value), node => node.GetValue<double>()).Execute();
        new RegisterIoCDependencyValueType<bool>("bool", value => JsonValue.Create(value), node => node.GetValue<bool>()).Execute();
        new RegisterIoCDependencyValueType<string>("string", value => JsonValue.Create(value)!, node => node.GetValue<string>()).Execute();
        new RegisterIoCDependencyValueType<Angle>("angle", value => JsonValue.Create(value.Numerator),
            node => new Angle(node.GetValue<int>())).Execute();
        new RegisterIoCDependencyValueType<Vector>("vector",
            value => new JsonArray(value.Coordinates.Select(coordinate => (JsonNode?)JsonValue.Create(coordinate)).ToArray()),
            node => new Vector(node.AsArray().Select(coordinate => coordinate!.GetValue<int>()).ToArray())).Execute();
        Func<JsonObject, string> write = Writer is { } writer
            ? new SnapshotDocumentFormat(writer, Input).Write : snapshot => snapshot.ToJsonString();
        Register(SerializationDependencies.Snapshot, args => args is [IGame game, Action<string> sink]
            ? new SnapshotGameCommand(game, Storage, items, commands, sink)
            {
                SaveExtensions = GameSnapshotExtensions.Save,
                WriteDocument = write
            }
            : throw new ArgumentException("A snapshot requires a game and a receiver of the result."));
        Register(SerializationDependencies.Restore, args =>
        {
            if (args is not [string payload])
            {
                throw new ArgumentException("A restore requires the serialized game.");
            }
            var snapshot = Input.ReadSnapshot(payload);
            var game = Ioc.Resolve<IGame>(GameDependencies.Create, snapshot.GameId);
            List<ICommand> restoreSteps =
            [
                new RestoreItemsCommand(snapshot.Items, Storage,
                    Ioc.Resolve<IGameItemFactory>(GameItemFactoryDependencies.Factory), item => GameInputCompatibility.DecodeProperties(item, codec))
            ];
            GameSnapshotExtensions.Restore(game, GameInputCompatibility.ToNode(snapshot.Extensions)?.AsObject(),
                new CommandReceiver(restoreSteps.Add));
            game.Post(new RestoreGameStateCommand(restoreSteps.ToArray()));
            snapshot.Commands.Select(node => GameInputCompatibility.ToNode(node)!.AsObject()).ToList()
                .ForEach(node => game.Post(commands.Read(node)));
            return game;
        });
    }

    private static object Checked(object[] args, string message, object result) =>
        args.Length == 0 ? result : throw new ArgumentException(message);

    private static IGameItemStorage Storage() =>
        Ioc.Resolve<IBattleContext>(BattleContextDependencies.Context).Storage;

    private static void Register(string key, Func<object[], object> strategy) =>
        Ioc.Resolve<App.ICommand>("IoC.Register", key, strategy).Execute();
}
