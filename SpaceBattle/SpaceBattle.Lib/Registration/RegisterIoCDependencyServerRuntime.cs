namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyServerRuntime(ServerOptions options) : ICommand
{
    internal IGameInputFacade Input { get; init; } = GameInputFacade.Default;

    public void Execute()
    {
        new RegisterIoCDependencyGameSnapshot { Input = Input }.Execute();
        new RegisterIoCDependencyGameItems().Execute();
        options.ItemKinds.ToList().ForEach(kind => new RegisterIoCDependencyItemKind(kind.Key, kind.Value).Execute());
        new RegisterIoCDependencyItemKindDefinitions(options.ItemKindDefinitionsPath, options.ItemKinds).Execute();
        new RegisterIoCDependencyShipDefaults(options.ItemKinds).Execute();
        new RegisterIoCDependencyManagedGames().Execute();
        new RegisterIoCDependencyGameTransfer(options.InboxCapacity).Execute();
        new RegisterIoCDependencyRebalancing().Execute();
        if (options.LoadTolerance is { } tolerance) new RegisterIoCDependencyBoundedLoadRouting(tolerance, options.LoadProbes).Execute();
        new RegisterIoCDependencyThreadRemoval().Execute();
    }
}
