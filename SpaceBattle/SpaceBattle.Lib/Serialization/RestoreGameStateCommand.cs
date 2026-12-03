namespace SpaceBattle.Lib;

internal sealed class RestoreGameStateCommand(IReadOnlyCollection<ICommand> restoreSteps) : ITransientGameCommand
{
    private readonly IReadOnlyCollection<ICommand> _restoreSteps = restoreSteps ?? throw new ArgumentNullException(nameof(restoreSteps));
    private int _completedSteps;

    public void Execute()
    {
        foreach (var step in _restoreSteps.Skip(_completedSteps))
        {
            step.Execute();
            _completedSteps++;
        }
    }
}
