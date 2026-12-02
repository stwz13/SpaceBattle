namespace SpaceBattle.Lib;

internal sealed class RestoreGameStateCommand(IReadOnlyCollection<ICommand> restoreSteps) : ITransientGameCommand
{
    private readonly IReadOnlyCollection<ICommand> _restoreSteps = restoreSteps ?? throw new ArgumentNullException(nameof(restoreSteps));
    private bool _restored;

    public void Execute()
    {
        if (_restored) return;
        foreach (var step in _restoreSteps) step.Execute();
        _restored = true;
    }
}
