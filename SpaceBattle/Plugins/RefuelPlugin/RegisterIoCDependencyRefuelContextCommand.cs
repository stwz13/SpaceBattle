namespace SpaceBattle.Lib;

public class RegisterIoCDependencyRefuelContextCommand : ICommand
{
    private readonly ICommand _registration;

    public RegisterIoCDependencyRefuelContextCommand(string dependencyKey, string targetRole, string sourceRole)
    {
        _registration = ContextCommandRegistration.ForPair<IRefuelTarget, IRefuelSource>(dependencyKey, targetRole, sourceRole,
            (target, source) => new RefuelCommand(target, source), "Refuelling needs two different roles.");
    }

    public void Execute() => _registration.Execute();
}
