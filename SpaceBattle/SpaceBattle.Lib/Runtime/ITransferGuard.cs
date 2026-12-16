namespace SpaceBattle.Lib;

internal interface ITransferGuard
{
    bool Frozen { get; }

    static IEnumerable<IManagedGameHost> RequireResolved(IEnumerable<IManagedGameHost> hosts)
    {
        if (hosts.OfType<ITransferGuard>().Any(host => host.Frozen))
            throw new ServerOverloadedException("Resolve the pending transfer before changing the topology.");
        return hosts;
    }
}
