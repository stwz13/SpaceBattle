using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using Platform.Contracts;

namespace Platform.Loader;

/// <summary>One collectible set of trusted contract assemblies per installation.</summary>
public sealed class ContractCatalog : IContractResolver, IDisposable
{
    private readonly AssemblyLoadContext _context = new(null, isCollectible: true);
    private readonly Dictionary<string, ApplicationReference> _references = new(StringComparer.OrdinalIgnoreCase);

    public void Add(string path, PackageIdentity identity)
    {
        if (StringComparer.OrdinalIgnoreCase.Equals(identity.Id, typeof(IApplicationModule).Assembly.GetName().Name))
            throw new InvalidDataException("Platform contracts are supplied by the host.");
        using var file = File.OpenRead(path);
        if (!StringComparer.OrdinalIgnoreCase.Equals(Convert.ToHexString(SHA256.HashData(file)), identity.Sha256))
            throw new InvalidDataException("Contract checksum mismatch.");
        file.Position = 0;
        var assembly = _context.LoadFromStream(file);
        var name = assembly.GetName();
        if (name.Name != identity.Id || name.Version!.ToString() != identity.Version)
            throw new InvalidDataException("Wrong contract identity.");
        _references.Add(identity.Id, new ApplicationReference(assembly));
    }

    public Assembly? Resolve(AssemblyName name) => _references.GetValueOrDefault(name.Name!)?.Resolve(name);

    public void Dispose() => _context.Unload();
}
