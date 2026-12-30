using Platform.Contracts;
using Platform.Runtime;

namespace Adapters.Execution;

public sealed class AuthorizationProxy : IAccess
{
    private readonly IAccess _fallback;
    private readonly IReadOnlyDictionary<Permission, IAuthorizationPolicy> _policies;

    public AuthorizationProxy(IAccess fallback, IEnumerable<IAuthorizationPolicy> policies)
    {
        ArgumentNullException.ThrowIfNull(fallback);
        _fallback = fallback;
        _policies = policies.ToDictionary(policy => policy.Permission);
    }

    public static AuthorizationProxy From(ProfileScope scope) =>
        new(scope.GetOptional<IAccess>() ?? new LocalAccess(), scope.GetAll<IAuthorizationPolicy>());

    public bool Allows(string subject, Permission permission) =>
        !string.IsNullOrWhiteSpace(subject) && (_policies.TryGetValue(permission, out var policy)
            ? policy.Allows(subject)
            : _fallback.Allows(subject, permission));
}
