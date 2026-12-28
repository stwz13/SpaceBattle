namespace SpaceBattle.Lib;

internal sealed class GameHandoff(IManagedGameRegistry registry, SemaphoreSlim lifecycle,
    Func<List<IMessage>> TransferBuffer, int capacity)
    : InstanceHandoff<IManagedGameHost, IRemoteServer, string, IGameArrival>
{
    private readonly Func<List<IMessage>> _buffer = TransferBuffer ?? throw new ArgumentNullException(nameof(TransferBuffer));

    protected override IManagedGameHost Find(string id)
    {
        if (!lifecycle.Wait(0)) throw new ServerOverloadedException("Server management is in progress.");
        try
        {
            var host = registry.FindManaged(id);
            ITransferGuard.RequireResolved([host]);
            return host;
        }
        catch { lifecycle.Release(); throw; }
    }

    protected override async Task<string> Freeze(IManagedGameHost source)
    {
        try { return await source.BeginTransfer(_buffer(), capacity).ConfigureAwait(false); }
        finally { lifecycle.Release(); }
    }

    protected override Task<IGameArrival> Prepare(IRemoteServer peer, string image) => peer.Receive(image);
    protected override void Publish(IManagedGameHost source, IGameArrival arrival, IRemoteServer peer) =>
        source.CommitTransfer(arrival, peer);
    protected override Task Resume(IManagedGameHost source) =>
        source.State == GameHostState.Moving ? source.CancelTransfer() : Task.CompletedTask;
    protected override Exception Conflict() => new TransferConflictException();
}
