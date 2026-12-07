using System.Text.Json;
using System.Text.Json.Serialization;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class RoundProgramOrderDispatcher(IMessageInterpreter interpreter)
{
    private readonly IMessageInterpreter _interpreter = interpreter ?? throw new ArgumentNullException(nameof(interpreter));
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public bool Dispatch(PlayerIdentity player, ProgramOrder? order)
    {
        if (order is null) return false;
        var message = new Message(player.GameId, FleetOrderCommand.Name, JsonSerializer.SerializeToElement(order, Json));
        _interpreter.Interpret(new AuthenticatedMessage(message, player.PlayerId)).Execute();
        return true;
    }
}
