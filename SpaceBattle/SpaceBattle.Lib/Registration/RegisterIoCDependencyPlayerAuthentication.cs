using ICommand = Platform.Runtime.ICommand;
using System.Text.Json;
using System.Text.Json.Nodes;
using App;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyPlayerAuthentication(IPlayerTokenValidator validator) : ICommand
{
    private readonly IPlayerTokenValidator _validator = validator ?? throw new ArgumentNullException(nameof(validator));

    public void Execute()
    {
        IoCRegistrar.Register(AuthenticationDependencies.Validator, _ => _validator);
        IoCRegistrar.Register(AuthenticationDependencies.Authenticate, args =>
        {
            if (args is not [IMessage message, PlayerIdentity player]) throw new ArgumentException("Expected message and authenticated player.");
            if (message.GameId != player.GameId) throw new UnauthorizedAccessException("The token belongs to another game.");
            return new AuthenticatedMessage(new Message(message.GameId, message.Command,
                message.Args.ValueKind == JsonValueKind.Undefined ? JsonSerializer.SerializeToElement<object?>(null) : message.Args), player.PlayerId);
        });
        var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Current"));
        var interpreter = new DelegatingMessageInterpreter(() => ScopeExecution.InScope(scope,
            () => Ioc.Resolve<IMessageInterpreter>(MessagePipelineDependencies.Interpreter)));
        var serializer = new AuthenticatedCommandSerializer(interpreter,
            message => new JsonObject
            {
                ["gameId"] = message.GameId,
                ["playerId"] = message.PlayerId,
                ["command"] = message.Command,
                ["args"] = JsonNode.Parse(message.Args.GetRawText())
            }, node => new AuthenticatedMessage(new Message(node["gameId"]!.GetValue<string>(),
                node["command"]!.GetValue<string>(), JsonSerializer.SerializeToElement(node["args"])), node["playerId"]!.GetValue<string>()),
            (inner, message) => new InterpretMessageCommand(inner, message));
        Ioc.Resolve<List<ICommandSerializer>>(SerializationDependencies.CommandSerializers).Insert(0, serializer);
    }
}
