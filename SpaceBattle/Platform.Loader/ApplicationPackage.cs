using System.Security.Cryptography;
using Platform.Contracts;

namespace Platform.Loader;

/// <summary>Trusted module entry assembly. Dispose only after all consuming profiles have stopped.</summary>
public sealed class ApplicationPackage : IDisposable
{
    private readonly PackageLoadContext _context;
    private readonly IReadOnlyList<IApplicationModule> _modules;
    private bool _disposed;

    private ApplicationPackage(PackageLoadContext context, PackageIdentity identity, IApplicationModule[] modules)
    {
        _context = context;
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

    public static ApplicationPackage Open(string path, PackageIdentity expected)
    {
        var absolute = Path.GetFullPath(path);
        using var file = File.OpenRead(absolute);
        var digest = Convert.ToHexString(SHA256.HashData(file));
        if (!digest.Equals(expected.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Package checksum mismatch.");
        file.Position = 0;
        var context = new PackageLoadContext(absolute, true);
        try
        {
            var assembly = context.LoadFromStream(file);
            var name = assembly.GetName();
            if (name.Name != expected.Id || name.Version?.ToString() != expected.Version)
                throw new InvalidDataException("Wrong package identity.");
            var modules = assembly.GetExportedTypes()
                .Where(type => type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters &&
                    typeof(IApplicationModule).IsAssignableFrom(type))
                .OrderBy(type => type.FullName, StringComparer.Ordinal)
                .Select(type => type.GetConstructor(Type.EmptyTypes) is { } constructor
                    ? (IApplicationModule)constructor.Invoke(null)
                    : throw new InvalidDataException($"Missing entry constructor for {type.Name}.")).ToArray();
            if (modules.Length == 0) throw new InvalidDataException("No application modules.");
            return new ApplicationPackage(context, expected, modules);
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
