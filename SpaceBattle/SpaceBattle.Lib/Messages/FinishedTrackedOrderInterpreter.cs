namespace SpaceBattle.Lib;

internal sealed class FinishedTrackedOrderInterpreter(IMessageInterpreter inner, Func<BattleProgress?> progress) : IMessageInterpreter
{
    private readonly IMessageInterpreter _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly Func<BattleProgress?> _progress = progress ?? throw new ArgumentNullException(nameof(progress));

    public ICommand Interpret(IMessage message)
    {
        if (message is ITrackedOrderMessage && _progress()?.IsFinished == true) throw new BattleFinishedException();
        return _inner.Interpret(message);
    }
}
