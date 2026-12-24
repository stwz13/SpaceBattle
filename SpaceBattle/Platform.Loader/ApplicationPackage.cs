using System.Reflection;
using System.Security.Cryptography;
using Platform.Contracts;

namespace Platform.Loader;

/// <summary>Trusted module entry assembly. Dispose only after all consuming profiles have stopped.</summary>
public sealed class ApplicationPackage : IDisposable
{
    private readonly PackageLoadContext _context;
    private readonly Assembly _entry;
    private readonly IReadOnlyList<IApplicationModule> _modules;
    private bool _disposed;

    private ApplicationPackage(PackageLoadContext context, Assembly entry, PackageIdentity identity, IApplicationModule[] modules)
    {
        _context = context;
        _entry = entry;
        Identity = identity;
        _modules = Array.AsReadOnly(modules);
    }

    public PackageIdentity Identity { get; }
    public IReadOnlyList<IApplicationModule> Modules
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _modules;
        }
    }

    public static ApplicationPackage Open(string path, PackageIdentity expected) => Open(path, expected, null);

    public ApplicationPackage OpenExtension(string path, PackageIdentity expected)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return Open(path, expected, new ApplicationReference(_entry).Resolve);
    }

    public static ApplicationPackage OpenWithContracts(string path, PackageIdentity expected, IContractResolver contracts)
        => Open(path, expected, contracts.Resolve);

    public ApplicationPackage OpenExtension(string path, PackageIdentity expected, IContractResolver contracts)
    {
        var application = new ApplicationReference(_entry);
        return Open(path, expected, name => application.Resolve(name) ?? contracts.Resolve(name));
    }

    private static ApplicationPackage Open(string path, PackageIdentity expected, Func<AssemblyName, Assembly?>? shared)
    {
        var absolute = Path.GetFullPath(path);
        using var file = File.OpenRead(absolute);
        var digest = Convert.ToHexString(SHA256.HashData(file));
        if (!digest.Equals(expected.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Package checksum mismatch.");
        file.Position = 0;
        var context = new PackageLoadContext(absolute, true, shared);
        try
        {
            var assembly = context.LoadFromStream(file);
            var name = assembly.GetName();
            if (name.Name != expected.Id || name.Version!.ToString() != expected.Version)
                throw new InvalidDataException("Wrong package identity.");
            // Check even references that are only used when a command runs.
            if (shared != null)
                foreach (var reference in assembly.GetReferencedAssemblies()) shared(reference);
            var modules = ApplicationModuleDiscovery.Create(assembly.GetExportedTypes());
            if (modules.Length == 0) throw new InvalidDataException("No application modules.");
            return new ApplicationPackage(context, assembly, expected, modules);
        }
        catch
        {
            context.Unload();
            throw;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _context.Unload();
    }
}
