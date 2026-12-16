namespace SpaceBattle.Lib;

public sealed class RoleAction<T>
{
    private readonly ActionRole<T>[] _roles;

    public RoleAction(IEnumerable<ActionRole<T>> roles)
    {
        ArgumentNullException.ThrowIfNull(roles);
        _roles = roles.ToArray();
        if (_roles.Length == 0 || _roles.Any(role => role is null) ||
            _roles.Select(role => role.Name).Distinct(StringComparer.Ordinal).Count() != _roles.Length)
            throw new ArgumentException("Expected at least one role and unique role names.", nameof(roles));
    }

    public ICommand Bind(string player, T arguments, Func<string, string, IGameItem> resolve,
        IAuthorizationPolicy policy, Func<ICommandContext, ICommand> compose)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(player);
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(resolve);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(compose);
        var participants = new Dictionary<string, IGameItem>(StringComparer.Ordinal);
        foreach (var role in _roles)
        {
            var id = role.Identify(arguments);
            if (string.IsNullOrWhiteSpace(id))
                throw new MessageFormatException($"Missing identifier for role '{role.Name}'.");
            participants.Add(role.Name, resolve(role.Name, id));
        }

        var context = new CommandContext(participants);
        return new AuthorizedActionCommand(
            () => _roles.All(role => policy.IsAllowed(player, role.Permission, context.GetItem(role.Name))),
            () => compose(context),
            () => throw new UnauthorizedAccessException("The requested action is not permitted for all participants."));
    }
}
