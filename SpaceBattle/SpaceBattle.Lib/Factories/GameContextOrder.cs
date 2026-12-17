using OrderArguments = (string Actor, System.Collections.Generic.IReadOnlyDictionary<string, string> Roles);

namespace SpaceBattle.Lib;

public class GameContextOrder : IGameContextOrder
{
    public GameContextOrder(string action, string actorRole, IEnumerable<string> otherRoles)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(actorRole);
        ArgumentNullException.ThrowIfNull(otherRoles);
        var roles = otherRoles.ToArray();
        if (roles.Any(string.IsNullOrWhiteSpace) ||
            roles.Append(actorRole).Distinct(StringComparer.Ordinal).Count() != roles.Length + 1)
            throw new ArgumentException("The order requires distinct, nonempty role names.", nameof(otherRoles));

        Action = action;
        ActorRole = actorRole;
        OtherRoles = Array.AsReadOnly(roles);
        Binding = new RoleAction<OrderArguments>(roles.Select(role =>
            new ActionRole<OrderArguments>(role, action, args => args.Roles[role]))
            .Prepend(new ActionRole<OrderArguments>(actorRole, action, args => args.Actor)));
    }

    public RoleAction<OrderArguments> Binding { get; }
    public string Action { get; }
    public string ActorRole { get; }
    public IReadOnlyList<string> OtherRoles { get; }
}
