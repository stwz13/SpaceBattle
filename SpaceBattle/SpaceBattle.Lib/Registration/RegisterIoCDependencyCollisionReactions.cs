namespace SpaceBattle.Lib;

public static class RegisterIoCDependencyCollisionReactions
{
    private const string Key = "GamePlugins.CollisionReactions";

    public static void Register(Func<IEnumerable<ICollisionReaction>> reactions)
    {
        ArgumentNullException.ThrowIfNull(reactions);
        IoCRegistrar.Register(Key, _ => reactions().ToArray());
    }

    public static ICommand Contact(IGamePluginServices services, IGameItem source, IGameItem target,
        Func<ICommand> standard, Action retire) => new CallbackCommand(() =>
    {
        services.ExecuteAction(() =>
        {
            var command = ScopeExecution.TryResolve<ICollisionReaction[]>(Key, out var reactions)
                ? reactions.Select(reaction => reaction.Select(source, target)).FirstOrDefault(candidate => candidate is not null)
                : null;
            (command ?? standard()).Execute();
        });
        retire();
    });
}
