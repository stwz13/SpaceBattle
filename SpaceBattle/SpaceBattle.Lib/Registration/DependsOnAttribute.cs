namespace SpaceBattle.Lib;

/// <summary>Requires the selected game to include the specified package identifier.</summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class DependsOnAttribute : Attribute
{
    public DependsOnAttribute(params string[] packages)
    {
        ArgumentNullException.ThrowIfNull(packages);
        if (packages.Length == 0 || packages.Any(package => string.IsNullOrWhiteSpace(package) || package != package.Trim()))
            throw new ArgumentException("Expected one or more game plugin package identifiers.", nameof(packages));
        Packages = Array.AsReadOnly(packages.ToArray());
    }

    public IReadOnlyList<string> Packages { get; }
}
