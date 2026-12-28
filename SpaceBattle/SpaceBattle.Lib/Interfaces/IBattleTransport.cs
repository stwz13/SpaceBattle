namespace SpaceBattle.Lib;

public interface IBattleTransport
{
    Task<IBattleEndpoint> OpenAsync(IExecutionRegistration execution, IServerExtension module, string[] arguments);
}
