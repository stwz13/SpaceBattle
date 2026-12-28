namespace SpaceBattle.Lib;

public interface IGameSession : IGameIdAdmission
{
    IGameRuntime Runtime { get; }
    ISnapshotStore Store { get; }
    Task Start();
    Task Stop();
}
