namespace SpaceBattle.Lib;

internal sealed class NamedOrderErrorRecovery(IErrorRecovery inner, NamedErrorActions actions, string gameId) : IErrorRecovery
{
    public void Execute(Action execute) => inner.Execute(() => actions.Execute(gameId, FailureSite.Order, execute));
}
