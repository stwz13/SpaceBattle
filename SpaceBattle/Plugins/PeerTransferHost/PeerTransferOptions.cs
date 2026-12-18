namespace SpaceBattle.Http;

internal sealed class PeerTransferOptions
{
    public string RoutesPath { get; set; } = "data/transfer-routes.json";
    public string SharedKey { get; set; } = string.Empty;
    public Dictionary<string, string> Peers { get; set; } = new(StringComparer.Ordinal);
    public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(10);
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(1);
    public TimeSpan PreparedLifetime { get; set; } = TimeSpan.FromSeconds(60);

    public static bool IsPeerAddress(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
        && string.IsNullOrEmpty(uri.UserInfo) && uri.AbsolutePath == "/"
        && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment);
}
