namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyServerRuntime(ServerOptions options) : ICommand
{
    private readonly IGameIdAdmission? _admission;

    internal RegisterIoCDependencyServerRuntime(ServerOptions options, IGameIdAdmission admission) : this(options) =>
        _admission = admission ?? throw new ArgumentNullException(nameof(admission));

    public void Execute()
    {
        new RegisterIoCDependencyGameSnapshot(options.OptionalItemProperties).Execute();
        new RegisterIoCDependencyGameItems().Execute();
        options.ItemKinds.ToList().ForEach(kind => new RegisterIoCDependencyItemKind(kind.Key, kind.Value).Execute());
        new RegisterIoCDependencyItemKindDefinitions(options.ItemKindDefinitionsPath, options.ItemKinds).Execute();
        new RegisterIoCDependencyShipDefaults(options.ItemKinds).Execute();
        new RegisterIoCDependencyManagedGames { Admission = _admission }.Execute();
        new RegisterIoCDependencyGameTransfer(options.InboxCapacity).Execute();
        new RegisterIoCDependencyRebalancing().Execute();
        if (options.LoadTolerance is { } tolerance) new RegisterIoCDependencyBoundedLoadRouting(tolerance, options.LoadProbes).Execute();
        new RegisterIoCDependencyThreadRemoval().Execute();
    }
}
