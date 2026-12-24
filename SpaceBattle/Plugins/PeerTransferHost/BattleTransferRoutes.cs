namespace SpaceBattle.Http;

internal sealed class BattleTransferRoutes : ITransferRouteMatcher
{
    public bool Matches(IReadOnlyList<string> resource) =>
        resource is ["state" or "result" or "round" or "replay"] or ["orders", _];
}
