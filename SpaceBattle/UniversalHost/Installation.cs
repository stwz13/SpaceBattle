using Adapters.Execution;
using Platform.Loader;

public sealed record Installation(PackageIdentity Application, string Tenant, string Instance, Owner Owner,
    PackageIdentity? Extensions = null, PackageIdentity[]? Packages = null, string? ApplicationModule = null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public IEnumerable<PackageIdentity> Identities => new[] { Application }
        .Concat(Extensions is null ? [] : [Extensions]).Concat(Packages ?? []);

    public string Fingerprint() => Packages is not { Length: > 0 } && ApplicationModule is null
        ? Wire.Hash(new { Application, Extensions })
        : Wire.Hash(new { Application, Extensions, Packages, ApplicationModule });
}
