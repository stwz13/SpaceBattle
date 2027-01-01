namespace SpaceBattle.Lib;

public interface IHostPhase
{
    string Name { get; }
    bool CanExecute => false;
    bool CanBeginMove => false;
    bool HasLocalOwner => false;
    bool TransferPending => false;
    bool ForwardsMessages => false;
    IHostPhase Stop() => StoppedHostPhase.Instance;

    IHostPhase BeginMove() => throw new InvalidOperationException("The game is not running.");
    IHostPhase Resume() => throw new InvalidOperationException("The game no longer belongs to this host.");
    IHostPhase MarkMoved() => throw new InvalidOperationException("The game has no active transfer.");
}
