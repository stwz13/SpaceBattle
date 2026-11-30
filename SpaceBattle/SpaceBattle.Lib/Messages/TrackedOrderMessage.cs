using System.Text.Json;

namespace SpaceBattle.Lib;

internal sealed class TrackedOrderMessage(IAuthenticatedMessage message, Guid id) : IAuthenticatedMessage
{
    private readonly IAuthenticatedMessage _message = message ?? throw new ArgumentNullException(nameof(message));
    public Guid OrderId { get; } = id;
    public string GameId => _message.GameId;
    public string Command => _message.Command;
    public JsonElement Args => _message.Args;
    public string PlayerId => _message.PlayerId;
}
