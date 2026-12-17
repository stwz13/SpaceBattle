namespace SpaceBattle.Lib;

public class RegisterIoCDependencyDamageContextCommand : ICommand
{
    private readonly ICommand _registration;

    public RegisterIoCDependencyDamageContextCommand(string dependencyKey, string targetRole, string sourceRole)
    {
        _registration = ContextCommandRegistration.ForPair<IDamageTarget, IDamageSource>(dependencyKey, targetRole, sourceRole,
            (target, source) => new ApplyDamageCommand(target, source), "Damage needs two different roles.");
    }

    public void Execute() => _registration.Execute();
}
