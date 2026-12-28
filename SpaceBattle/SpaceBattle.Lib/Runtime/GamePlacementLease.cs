namespace SpaceBattle.Lib;

internal sealed class GamePlacementLease : IPlacementLease
{
    private readonly SemaphoreSlim _gate;
    private readonly IEnumerable<IManagedGameHost> _hosts;
    private readonly GameRelocation _relocation;

    public GamePlacementLease(SemaphoreSlim gate, IManagedGameRegistry registry, GameRelocation relocation)
    {
        _gate = gate;
        _relocation = relocation;
        if (!gate.Wait(0)) throw new ServerOverloadedException("Server management is in progress.");
        try { _hosts = ITransferGuard.RequireResolved(registry.Games); }
        catch
        {
            gate.Release();
            throw;
        }
    }

    public Task Rebalance() => _relocation.RelocateAll(_hosts);
    public void Dispose() => _gate.Release();
}
