namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyBattleModules : ICommand
{
    private readonly IBattleModule[] _modules;

    public RegisterIoCDependencyBattleModules(IEnumerable<IBattleModule> modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        _modules = modules.ToArray();
    }

    public void Execute() => IoCRegistrar.Register(BattleModuleDependencies.Install, args =>
        args is [BattleModuleContext context]
            ? _modules.Select(module => module.Install(context)).ToArray()
            : throw new ArgumentException("Installing battle modules requires a battle module context."));
}
