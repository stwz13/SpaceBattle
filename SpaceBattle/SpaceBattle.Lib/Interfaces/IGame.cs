namespace SpaceBattle.Lib;

public interface IGame : ICommand
{
    IGameAdmission? Admission => null;
    string Id { get; }
    bool HasCommands { get; }
    IReadOnlyCollection<ICommand> Pending { get; }
    void Post(ICommand command);
}
