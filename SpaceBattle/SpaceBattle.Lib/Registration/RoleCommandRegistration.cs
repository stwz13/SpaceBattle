using System.Text.Json;

namespace SpaceBattle.Lib;

public static class RoleCommandRegistration
{
    public static void RegisterRoleCommand(this IGamePluginRegistration registration, string command,
        IEnumerable<ActionRole<JsonElement>> roles,
        Func<IGamePluginServices, ICommandContext, IAuthenticatedMessage, ICommand> compose)
    {
        ArgumentNullException.ThrowIfNull(registration);
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        ArgumentNullException.ThrowIfNull(compose);
        var action = new RoleAction<JsonElement>(roles);
        registration.RegisterCommand(MessageDependencies.CommandKey(command), (services, args) =>
        {
            if (args is not [IAuthenticatedMessage message])
                throw new UnauthorizedAccessException("An authenticated message is required.");
            var policy = services.Resolve<IAuthorizationPolicy>(AuthorizationDependencies.Policy)
                ?? throw new UnauthorizedAccessException("A role policy is required.");
            var permissions = services.Resolve<IPlayerItemPermissions>(AuthenticationDependencies.ItemPermissions);
            var items = services.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);
            return action.Bind(message.PlayerId, message.Args, (_, id) =>
            {
                permissions.Check(message.PlayerId, id);
                return items.Get(id);
            }, policy, context => compose(services, context, message));
        });
    }
}
