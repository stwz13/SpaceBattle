namespace SpaceBattle.Lib;

public class RegisterIoCDependencyDamageContextCommand : ICommand
{
    private readonly TwoRoleCommandRegistration<IDamageTarget, IDamageSource> _registration;

    public RegisterIoCDependencyDamageContextCommand(string dependencyKey, string targetRole, string sourceRole)
    {
        _registration = new(dependencyKey, targetRole, sourceRole, "Damage needs two different roles.");
    }

    public void Execute() => _registration.Register((target, source) => new ApplyDamageCommand(target, source));
}
