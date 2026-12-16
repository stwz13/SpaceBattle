namespace SpaceBattle.Http;

internal static class PeerTransferRoutes
{
    public const string Root = "/internal/game-transfers";
    public const string Messages = "/messages";
    public const string Commit = "/commit";
    public const string Abort = "/abort";

    public static string Session(Guid id) => $"{Root}/{id:D}";
}
