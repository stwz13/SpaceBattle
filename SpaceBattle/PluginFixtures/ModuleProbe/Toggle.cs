using System.Text.Json;
using SpaceBattle.Lib;

internal sealed class Toggle : IAuthenticatedMessage
{
    public string PlayerId => "alice";
    public string GameId => "probe";
    public string Command => "Toggle";
    public JsonElement Args { get; } = JsonSerializer.SerializeToElement(new { id = "switch" });
}
