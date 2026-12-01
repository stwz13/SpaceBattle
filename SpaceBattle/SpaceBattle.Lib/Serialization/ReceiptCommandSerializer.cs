using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal sealed class ReceiptCommandSerializer(ICommandSerializer inner) : ICommandSerializer
{
    private readonly ICommandSerializer _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    public string Tag => _inner.Tag;
    public bool Handles(ICommand value) => _inner.Handles(value);

    public JsonObject Write(ICommand value)
    {
        var node = _inner.Write(value);
        if (value is InterpretMessageCommand { Message: TrackedOrderMessage tracked })
            node["orderId"] = JsonValue.Create(tracked.OrderId);
        return node;
    }

    public ICommand Read(JsonObject node)
    {
        var command = _inner.Read(node);
        return node["orderId"] is { } id && command is InterpretMessageCommand { Message: IAuthenticatedMessage message } interpreter
            ? interpreter.WithMessage(new TrackedOrderMessage(message, id.GetValue<Guid>())) : command;
    }
}
