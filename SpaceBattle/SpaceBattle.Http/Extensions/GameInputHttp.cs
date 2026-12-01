namespace SpaceBattle.Http;

internal static class GameInputHttp
{
    public static string? Format(string? contentType)
    {
        var media = contentType?.Split(';', 2)[0].Trim();
        if (string.IsNullOrEmpty(media) || media.Equals("text/plain", StringComparison.OrdinalIgnoreCase) ||
            media.EndsWith("+json", StringComparison.OrdinalIgnoreCase)) return null;
        var subtype = media[(media.IndexOf('/') + 1)..];
        return subtype.StartsWith("x-", StringComparison.OrdinalIgnoreCase) ? subtype[2..] : subtype;
    }
}
