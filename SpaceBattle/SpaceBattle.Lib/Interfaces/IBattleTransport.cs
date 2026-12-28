namespace SpaceBattle.Lib;

public interface IBattleTransport
{
    Task<IBattleEndpoint> OpenAsync(IBattleBinding binding, string[] arguments);
}
