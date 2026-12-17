namespace SpaceBattle.Lib;

public static class RegisterIoCDependencyCollisionReactions
{
    private const string Key = "GamePlugins.CollisionReactions";
    private static readonly GamePluginService<IEnumerable<ICollisionReaction>> Ordered =
        GamePluginService<IEnumerable<ICollisionReaction>>.DeclareTransient("Plugins.Collisions.Reactions");

    /// <summary>Compatibility entry point for an ordered sequence supplied by the host.</summary>
    public static void Register(Func<IEnumerable<ICollisionReaction>> reactions)
    {
        ArgumentNullException.ThrowIfNull(reactions);
        IoCRegistrar.Register(Key, _ => reactions().ToArray());
    }

    /// <summary>The selected profile fixes precedence independently of provider discovery order.</summary>
    public static void RegisterOrder(IGamePluginRegistration registration, params GamePluginService<ICollisionReaction>[] order)
    {
        ArgumentNullException.ThrowIfNull(registration);
        ArgumentNullException.ThrowIfNull(order);
        var selected = order.ToArray();
        foreach (var service in selected) registration.RequireDependency(service);
        registration.RegisterService(Ordered, services =>
            selected.Select(service => services.Resolve<ICollisionReaction>(service.Key)));
    }

    public static ICommand Contact(IGamePluginServices services, IGameItem source, IGameItem target,
        Func<ICommand> standard, Action retire) => new CallbackCommand(() =>
    {
        services.ExecuteAction(() =>
        {
            var command = Reactions().Select(reaction => reaction.Select(source, target))
                .FirstOrDefault(candidate => candidate is not null);
            (command ?? standard()).Execute();
        });
        // The action is already committed. Propagate cleanup errors without replaying the reaction.
        retire();
    });

    private static IEnumerable<ICollisionReaction> Reactions()
    {
        if (ScopeExecution.TryResolve<IEnumerable<ICollisionReaction>>(Ordered.Key, out var selected))
            return selected;
        return ScopeExecution.TryResolve<ICollisionReaction[]>(Key, out var legacy) ? legacy : [];
    }
}
