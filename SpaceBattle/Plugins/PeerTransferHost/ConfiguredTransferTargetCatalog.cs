using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class ConfiguredTransferTargetCatalog(IReadOnlyDictionary<string, IRemoteServer> routes,
    Func<string, bool?> isLoopback) : ITransferTargetCatalog
{
    private readonly IReadOnlyDictionary<string, IRemoteServer> _routes = routes ?? throw new ArgumentNullException(nameof(routes));
    private readonly Func<string, bool?> _isLoopback = isLoopback ?? throw new ArgumentNullException(nameof(isLoopback));

    public IReadOnlyList<TransferTarget> List() => _routes.Keys.Order(StringComparer.Ordinal)
        .Select(name => new TransferTarget(name, _isLoopback(name))).ToArray();
}
