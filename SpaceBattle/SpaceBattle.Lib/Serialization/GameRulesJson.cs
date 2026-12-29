using System.Text.Json;

namespace SpaceBattle.Lib;

public static class GameRulesJson
{
    public static GameActionRules Read(JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object) throw new JsonException("Expected a rules object.");
        try
        {
            return GameInputCompatibility.ToRules(GameInputFacade.Default.ReadRules(body.GetRawText()));
        }
        catch (FormatException error) when (UsesJsonException(body))
        {
            throw new JsonException(error.Message, error);
        }
    }

    private static bool UsesJsonException(JsonElement body) =>
        (body.TryGetProperty("schemaVersion", out var version) && version.ValueKind != JsonValueKind.Array)
        || (!body.TryGetProperty("plugins", out _) && !body.TryGetProperty("availableActions", out _));
}
