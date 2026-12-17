namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyGameOrders(IEnumerable<IGameOrderModule> modules) : ICommand
{
    internal const string Modules = "GamePlugins.OrderModules";

    public void Execute()
    {
        var bindings = Array.AsReadOnly(modules.ToArray());
        foreach (var binding in bindings) binding.Execute();
        IoCRegistrar.Register(Modules, _ => bindings);
    }
}
