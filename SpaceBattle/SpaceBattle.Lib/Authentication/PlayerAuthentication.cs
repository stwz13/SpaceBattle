using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed record PlayerIdentity(string PlayerId, string GameId, bool CanTransfer);

public interface IPlayerTokenValidator { Task<PlayerIdentity> Validate(string token); }

public sealed class AuthenticatedMessage(IMessage message, string playerId) : IAuthenticatedMessage
{
    public string PlayerId { get; } = playerId;
    public string GameId => message.GameId;
    public string Command => message.Command;
    public JsonElement Args => message.Args;
}
