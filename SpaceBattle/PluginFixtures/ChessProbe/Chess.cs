using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.PluginFixtures;

public sealed class Chess : IGamePlugin
{
    private static readonly GamePluginService<Board> State = GamePluginService<Board>.Declare("Plugins.Chess.Board");

    public void Configure(IGamePluginRegistration r)
    {
        r.RegisterService(State, _ => new Board());
        r.RegisterItemKind(new GamePluginItemKind("ChessSeat", ["Owner"], serverManaged: true));
        r.RegisterInitialization(services =>
        {
            var players = services.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants);
            if (players.Count != 2) throw new ArgumentException("Chess requires two participants.");
            var creator = services.Resolve<IItemCreator>(ItemDependencies.Creator);
            creator.Create("ChessSeat", "white", [new("Owner", players[0])]);
            creator.Create("ChessSeat", "black", [new("Owner", players[1])]);
        });
        r.RegisterCommand(MessageDependencies.CommandKey("ChessMove"), (services, args) =>
        {
            if (args is not [IAuthenticatedMessage message]) throw new UnauthorizedAccessException("Expected a player.");
            var players = services.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants);
            return new CallbackCommand(() => services.Resolve<Board>(State.Key).Move(
                message.PlayerId == players[0] ? "white" : "black",
                message.Args.GetProperty("from").GetString()!, message.Args.GetProperty("to").GetString()!));
        });
        r.RegisterService(GameProjections.State, services => _ => PositionDocument(services));
        r.RegisterService(GameProjections.Result, services => _ =>
            services.Resolve<Board>(State.Key).Position.LastCapture is { } color
                ? new JsonObject { ["capturedBy"] = color } : null);
        r.RegisterService(GameProjections.ProgramTurn, services => player =>
        {
            if (!services.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants).Contains(player.PlayerId))
                return null;
            return new JsonObject { ["board"] = PositionDocument(services), ["playerId"] = "ignored" };
        });
        r.RegisterSnapshotSection("chess", services => JsonSerializer.SerializeToNode(services.Resolve<Board>(State.Key).Position),
            (services, node) => services.Resolve<Board>(State.Key).Position = node.Deserialize<Position>()!);
    }

    private static JsonObject PositionDocument(IGamePluginServices services) =>
        JsonSerializer.SerializeToNode(services.Resolve<Board>(State.Key).Position, new JsonSerializerOptions(JsonSerializerDefaults.Web))!.AsObject();

    private sealed class Board
    {
        public Position Position { get; set; } = new("white", new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["e2"] = "white", ["f2"] = "white", ["e7"] = "black", ["f7"] = "black"
        });

        public void Move(string color, string from, string to)
        {
            var pieces = Position.Pieces;
            if (color != Position.Turn || !Square(from) || !Square(to) || !pieces.TryGetValue(from, out var pawn) || pawn != color)
                throw new InvalidOperationException("The selected pawn cannot be moved on this turn.");
            var direction = color == "white" ? 1 : -1;
            var target = pieces.GetValueOrDefault(to);
            var ranks = to[1] - from[1];
            var files = Math.Abs(to[0] - from[0]);
            var step = files == 0 && target is null && (ranks == direction
                || (ranks == 2 * direction && from[1] == (color == "white" ? '2' : '7')
                    && !pieces.ContainsKey(string.Concat(from[0], (char)(from[1] + direction)))));
            var capture = files == 1 && ranks == direction && target is not null && target != color;
            if (!step && !capture) throw new InvalidOperationException("Illegal pawn move.");
            pieces.Remove(from);
            pieces[to] = color;
            Position = Position with { Turn = color == "white" ? "black" : "white", LastCapture = capture ? color : Position.LastCapture };
        }

        private static bool Square(string value) =>
            value.Length == 2 && value[0] is >= 'a' and <= 'h' && value[1] is >= '1' and <= '8';
    }

    private sealed record Position(string Turn, Dictionary<string, string> Pieces, string? LastCapture = null);
}
