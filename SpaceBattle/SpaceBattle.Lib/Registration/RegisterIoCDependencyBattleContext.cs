namespace SpaceBattle.Lib;

public class RegisterIoCDependencyBattleContext : ICommand
{
    private readonly IBattleContext _context;

    public RegisterIoCDependencyBattleContext(IBattleContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public void Execute() => new RegisterIoCDependencyGameWorld(_context).Execute();
}
