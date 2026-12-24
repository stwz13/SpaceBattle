using Platform.Contracts;
using Platform.Loader;

public sealed class InstallationPackages : IDisposable
{
    private readonly ContractCatalog _contracts = new();
    private readonly List<ApplicationPackage> _packages = [];
    public IEnumerable<IApplicationModule> Modules => _packages.SelectMany(package => package.Modules);
    public string ApplicationId { get; private set; } = null!;

    private InstallationPackages() { }

    public static InstallationPackages Open(string profilePath, Installation profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var directory = Path.GetDirectoryName(Path.GetFullPath(profilePath))!;
        var contracts = profile.Contracts ?? [];
        var identities = profile.Identities.Concat(contracts).ToArray();
        if (identities.Any(identity => identity is null || string.IsNullOrWhiteSpace(identity.Id) ||
            Path.GetFileName(identity.Id) != identity.Id) ||
            identities.Select(identity => identity.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != identities.Length)
            throw new InvalidDataException("Duplicate or invalid package identity.");
        var result = new InstallationPackages();
        try
        {
            string PathFor(PackageIdentity identity) => Path.Combine(directory, identity.Id + ".dll");
            foreach (var contract in contracts) result._contracts.Add(PathFor(contract), contract);
            var application = ApplicationPackage.OpenWithContracts(PathFor(profile.Application), profile.Application, result._contracts);
            result._packages.Add(application);
            foreach (var identity in profile.Identities.Skip(1))
                result._packages.Add(contracts.Length == 0
                    ? application.OpenExtension(PathFor(identity), identity)
                    : application.OpenExtension(PathFor(identity), identity, result._contracts));
            var applicationModules = application.Modules;
            result.ApplicationId = (profile.ApplicationModule is null
                ? applicationModules.Single()
                : applicationModules.Single(module => module.Id == profile.ApplicationModule)).Id;
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        foreach (var package in _packages.AsEnumerable().Reverse()) package.Dispose();
        _contracts.Dispose();
    }
}
