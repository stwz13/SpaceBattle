using Adapters.Execution;
using Platform.Loader;
using Platform.Runtime;

public sealed record Installation(PackageIdentity Application, string Tenant, string Instance, Owner Owner,
    PackageIdentity? Extensions = null, PackageIdentity[]? Packages = null, string? ApplicationModule = null)
{
    public WorkerSettings Workers { get; init; } = new();
    public PackageIdentity[]? Contracts { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public IEnumerable<PackageIdentity> Identities => new[] { Application }
        .Concat(Extensions is null ? [] : [Extensions]).Concat(Packages ?? []);

    public string Fingerprint() => Contracts is { Length: > 0 }
        ? Wire.Hash(new { Application, Extensions, Packages, ApplicationModule, Contracts })
        : Packages is not { Length: > 0 } && ApplicationModule is null
        ? Wire.Hash(new { Application, Extensions })
        : Wire.Hash(new { Application, Extensions, Packages, ApplicationModule });
}
