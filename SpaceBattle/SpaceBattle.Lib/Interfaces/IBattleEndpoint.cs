namespace SpaceBattle.Lib;

public interface IBattleEndpoint : IAsyncDisposable
{
    CancellationToken Stopping { get; }
    Task Transfer(string id, string destination);
}
