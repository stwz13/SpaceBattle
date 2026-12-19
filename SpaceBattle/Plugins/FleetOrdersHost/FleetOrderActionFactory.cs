namespace SpaceBattle.Lib;

internal sealed class FleetOrderActionFactory : IFleetOrderActionFactory
{
    private readonly IReadOnlyDictionary<string, IGameContextOrder> _schemas;
    private readonly IGameItemStorage _items;
    private readonly IAuthorizedActionFactory _single;
    private readonly IAuthorizationPolicy _policy;
    private readonly IPlayerItemPermissions _permissions;
    private readonly Func<string, ICommandContext, ICommand> _compose;

    public FleetOrderActionFactory(IReadOnlyDictionary<string, IGameContextOrder> schemas, IGameItemStorage items,
        IAuthorizedActionFactory single, IAuthorizationPolicy policy, IPlayerItemPermissions permissions,
        Func<string, ICommandContext, ICommand> compose)
    {
        ArgumentNullException.ThrowIfNull(schemas);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(single);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(permissions);
        ArgumentNullException.ThrowIfNull(compose);
        _schemas = schemas;
        _items = items;
        _single = single;
        _policy = policy;
        _permissions = permissions;
        _compose = compose;
    }

    public Func<string, bool> AllowsAction { get; init; } = _ => true;
    public Action<IGameItem> ValidateActor { get; init; } = _ => { };

    public ICommand Create(string player, string action, string actor, IReadOnlyDictionary<string, string> roles)
    {
        if (!AllowsAction(action))
            throw new UnauthorizedAccessException("The action is not available in this game.");
        if (!_schemas.TryGetValue(action, out var schema))
            return CreateSingle(player, action, actor, roles);

        if (roles.Count != schema.OtherRoles.Count || schema.OtherRoles.Any(role => !roles.ContainsKey(role)))
            throw new MessageFormatException($"Action '{action}' expects these additional roles: {string.Join(", ", schema.OtherRoles)}.");

        IGameItem Resolve(string role, string id)
        {
            if (role == schema.ActorRole) return OperationalActor(id);
            _permissions.Check(player, id);
            return _items.Get(id);
        }

        return schema.Binding.Bind(player, (actor, roles), Resolve, _policy, context => _compose(action, context));
    }

    private ICommand CreateSingle(string player, string action, string actor, IReadOnlyDictionary<string, string> roles)
    {
        if (roles.Count != 0)
            throw new MessageFormatException($"Action '{action}' has no additional roles.");
        return _single.Create(player, action, OperationalActor(actor));
    }

    private IGameItem OperationalActor(string id)
    {
        var item = _items.Get(id);
        ValidateActor(item);
        return item;
    }
}
