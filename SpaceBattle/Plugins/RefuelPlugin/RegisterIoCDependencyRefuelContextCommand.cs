namespace SpaceBattle.Lib;

public class RegisterIoCDependencyRefuelContextCommand : ICommand
{
    private readonly TwoRoleCommandRegistration<IRefuelTarget, IRefuelSource> _registration;

    public RegisterIoCDependencyRefuelContextCommand(string dependencyKey, string targetRole, string sourceRole)
    {
        _registration = new(dependencyKey, targetRole, sourceRole, "Refuelling needs two different roles.");
    }

    public void Execute() => _registration.Register((target, source) => new RefuelCommand(target, source));
}
