namespace SpaceBattle.Lib;

internal sealed class BattleMessageInterpreter(IMessageInterpreter inner, Func<BattleProgress?> progress) : IMessageInterpreter
{
    private readonly IMessageInterpreter _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly Func<BattleProgress?> _progress = progress ?? throw new ArgumentNullException(nameof(progress));

    public ICommand Interpret(IMessage message)
    {
        if (_progress()?.IsFinished == true)
        {
            if (message is ITrackedOrderMessage) throw new BattleFinishedException();
            throw new InvalidOperationException("The battle has already finished.");
        }
        return _inner.Interpret(message);
    }
}
