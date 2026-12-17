using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed record ProgramOrderPayload(string Command, JsonElement Args)
{
    public string WriteFor(PlayerIdentity player) => JsonSerializer.Serialize(For(player), JsonSerializerOptions.Web);

    public Message For(PlayerIdentity player) => new(player.GameId, Command, Args);
}
