namespace SpaceBattle.Http;

internal static class BotArenaAssets
{
    public const string Page = "bot-arena.html";

    public static bool Includes(string asset) => asset is
        "api.mjs" or "shell.mjs" or "session.mjs" or "lobby.mjs" or "lobby-rules.mjs" or
        "bots.mjs" or "bot-model.mjs" or "bot-autopilot.mjs" or "order-model.mjs" or "battle-state.mjs" or "live-battle.mjs" or
        "observation.mjs" or "radar.mjs" or "radar-model.mjs" or "theme.css" or "bot-arena.css";
}
