namespace SpaceBattle.Lib;

internal sealed class GameTickCommand(Func<ICommand> compose, Action completed) : ICommand
{
    private readonly Func<ICommand> _compose = compose ?? throw new ArgumentNullException(nameof(compose));
    private readonly Action _completed = completed ?? throw new ArgumentNullException(nameof(completed));

    public void Execute()
    {
        _compose().Execute();
        _completed();
    }
}
