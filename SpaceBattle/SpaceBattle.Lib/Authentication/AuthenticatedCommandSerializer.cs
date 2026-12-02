using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public sealed class AuthenticatedCommandSerializer(IMessageInterpreter interpreter,
    Func<IAuthenticatedMessage, JsonObject> write, Func<JsonObject, IAuthenticatedMessage> read,
    Func<IMessageInterpreter, IMessage, ICommand> command) : ICommandSerializer
{
    public const string FormatTag = "authenticated-message";
    public string Tag => FormatTag;
    public bool Handles(ICommand value) => value is IMessageCommand { Message: IAuthenticatedMessage };
    public JsonObject Write(ICommand value) => value is IMessageCommand { Message: IAuthenticatedMessage message }
        ? write(message) : throw new ArgumentException("Expected an authenticated message.");
    public ICommand Read(JsonObject node) => command(interpreter, read(node));
}
