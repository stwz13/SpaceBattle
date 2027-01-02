namespace SpaceBattle.Lib;

public interface IGameQueue
{
    /// <summary>Provides a queue with game admission when preparation is needed.</summary>
    IGameQueue? CreateAdmissionQueue() => null;
    IGameAdmission? Admission => null;

    bool HasCommands { get; }
    IReadOnlyCollection<ICommand> Pending { get; }
    void Enqueue(ICommand command);
    ICommand Dequeue();
}
