using Platform.Contracts;
using Platform.Loader;

public sealed class InstallationPackages : IDisposable
{
    private readonly List<ApplicationPackage> _packages = [];
    public IEnumerable<IApplicationModule> Modules => _packages.SelectMany(package => package.Modules);
    public string ApplicationId { get; private set; } = null!;
    public bool HasExtensions => _packages.Count > 1;

    private InstallationPackages() { }

    public static InstallationPackages Open(string profilePath, Installation profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var directory = Path.GetDirectoryName(Path.GetFullPath(profilePath))!;
        var identities = profile.Identities.ToArray();
        if (identities.Any(identity => identity is null || string.IsNullOrWhiteSpace(identity.Id) ||
            Path.GetFileName(identity.Id) != identity.Id) ||
            identities.Select(identity => identity.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != identities.Length)
            throw new InvalidDataException("Duplicate or invalid package identity.");
        var result = new InstallationPackages();
        try
        {
            foreach (var identity in identities)
                result._packages.Add(ApplicationPackage.Open(Path.Combine(directory, identity.Id + ".dll"), identity));
            var applicationModules = result._packages[0].Modules;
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
    }
}
