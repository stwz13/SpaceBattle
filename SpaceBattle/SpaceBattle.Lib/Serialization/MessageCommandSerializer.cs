using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public class MessageCommandSerializer : ICommandSerializer
{
    private readonly IMessageInterpreter _interpreter;

    public MessageCommandSerializer(IMessageInterpreter interpreter)
    {
        ArgumentNullException.ThrowIfNull(interpreter);
        _interpreter = interpreter;
    }

    public const string FormatTag = "message";
    public string Tag => FormatTag;

    public bool Handles(ICommand command) => command is IMessageCommand;

    public JsonObject Write(ICommand command)
    {
        if (command is not IMessageCommand interpret)
            throw new ArgumentException($"A command of type {command.GetType().Name} is not a message.", nameof(command));

        var message = interpret.Message;
        var node = new JsonObject
        {
            ["gameId"] = message.GameId,
            ["command"] = message.Command,
            ["args"] = JsonNode.Parse(message.Args.GetRawText()),
        };
        if (message is IAuthenticatedMessage authenticated)
            node["playerId"] = authenticated.PlayerId;
        return node;
    }

    public ICommand Read(JsonObject node)
    {
        IMessage message = new Message(node["gameId"]!.GetValue<string>(), node["command"]!.GetValue<string>(),
            JsonSerializer.SerializeToElement(node["args"]));
        if (node["playerId"] is { } player)
            message = new AuthenticatedMessage(message, player.GetValue<string>());
        return new InterpretMessageCommand(_interpreter, message);
    }
}
