namespace SpaceBattle.Lib;

public sealed class JwtOptions
{
    public string? Issuer { get; init; }
    public string? Audience { get; init; }
    public string? Secret { get; init; }

    public IServerModuleSettings AsSettings(IServerModuleSettings? fallback = null) =>
        new ModuleSettings<JwtOptions>("Jwt", this, fallback);

    public static (string Issuer, string Audience, string Secret) Read(ServerOptions options)
    {
        var source = options.ModuleSettings;
        var jwt = source?.Read<JwtOptions>("Jwt");
        return (
            jwt?.Issuer ?? source?.Read<string>("JwtIssuer") ?? "SpaceBattle",
            jwt?.Audience ?? source?.Read<string>("JwtAudience") ?? "Players",
            jwt?.Secret ?? source?.Read<string>("JwtSecret") ?? "");
    }
}
