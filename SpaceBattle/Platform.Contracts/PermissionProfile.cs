namespace Platform.Contracts;

public sealed class PermissionProfile : IAccess
{
    private readonly HashSet<Permission> _defaults;
    private readonly Dictionary<string, HashSet<Permission>> _grants;

    public PermissionProfile(IEnumerable<Permission> defaults, params (string Subject, Permission[] Permissions)[] grants)
    {
        _defaults = [.. defaults];
        _grants = grants.ToDictionary(g => g.Subject, g => g.Permissions.ToHashSet(), StringComparer.Ordinal);
    }

    public bool Allows(string subject, Permission permission) =>
        !string.IsNullOrWhiteSpace(subject) && _grants.GetValueOrDefault(subject, _defaults).Contains(permission);
}
