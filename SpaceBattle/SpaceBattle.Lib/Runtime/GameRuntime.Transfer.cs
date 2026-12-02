namespace SpaceBattle.Lib;

public sealed partial class GameRuntime : IRemoteServer
{
    internal IGameTransferService? Transfers { get; set; }
    public void Send(IMessage message) => Require(Transfers, nameof(Send)).Send(message);
    public Task Transfer(string id, IRemoteServer destination) => Require(Transfers, nameof(Transfer)).Transfer(id, destination);
    public Task<IGameArrival> Receive(string snapshot) => Require(Transfers, nameof(Receive)).Receive(snapshot);
}
