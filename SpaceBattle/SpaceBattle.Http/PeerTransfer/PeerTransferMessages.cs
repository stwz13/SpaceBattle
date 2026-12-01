using System.Text.Json;
using System.Text.Json.Serialization;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed record PeerPreparation(string Snapshot);

internal sealed record PeerMessage(string GameId, string Command,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] JsonElement Args, string? PlayerId)
{
    public static PeerMessage From(IMessage message) => new(message.GameId, message.Command, message.Args,
        (message as IAuthenticatedMessage)?.PlayerId);

    public IMessage Read()
    {
        if (string.IsNullOrWhiteSpace(GameId) || string.IsNullOrWhiteSpace(Command)
            || (PlayerId is not null && string.IsNullOrWhiteSpace(PlayerId)))
            throw new MessageFormatException("Invalid forwarded message.");
        var message = new Message(GameId, Command, Args);
        return PlayerId is null ? message : new AuthenticatedMessage(message, PlayerId);
    }
}

internal static class PeerTransferRoutes
{
    public const string Root = "/internal/game-transfers";
    public const string Messages = "/messages";
    public const string Commit = "/commit";
    public const string Abort = "/abort";

    public static string Session(Guid id) => $"{Root}/{id:D}";
}
