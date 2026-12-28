namespace SpaceBattle.Lib;

public interface IBattleBinding : IExecutionRegistration, IBattleExtension
{
    WorkerSettings Settings { get; }
}
