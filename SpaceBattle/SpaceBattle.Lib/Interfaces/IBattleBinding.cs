namespace SpaceBattle.Lib;

public interface IBattleBinding : IExecutionRegistration, IServerExtension
{
    WorkerSettings Settings { get; }
}
