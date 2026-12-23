using System.Reflection;

namespace Platform.Loader;

/// <summary>Shares the pinned application only within its own installation.</summary>
public sealed class ApplicationReference(Assembly entry)
{
    private readonly Assembly _entry = entry ?? throw new ArgumentNullException(nameof(entry));

    public Assembly? Resolve(AssemblyName reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        if (!StringComparer.OrdinalIgnoreCase.Equals(reference.Name, _entry.GetName().Name)) return null;
        if (!StringComparer.OrdinalIgnoreCase.Equals(reference.FullName, _entry.FullName))
            throw new InvalidDataException($"Incompatible application reference {reference.FullName}.");
        return _entry;
    }
}
