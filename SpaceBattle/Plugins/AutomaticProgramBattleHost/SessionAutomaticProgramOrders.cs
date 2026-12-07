using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class SessionAutomaticProgramOrders(IProgramOrderFlow orders, RoundProgramOrderDispatcher dispatcher, Action<string, Exception> report)
    : IProgramOrderFlow
{
    private readonly IProgramOrderFlow _orders = orders ?? throw new ArgumentNullException(nameof(orders));
    private readonly Action<string, Exception> _report = report ?? throw new ArgumentNullException(nameof(report));

    public async Task<ProgramOrder?> ReadOrder(PlayerIdentity player, CancellationToken cancellationToken)
    {
        try { return await _orders.ReadOrder(player, cancellationToken).ConfigureAwait(false); }
        catch (OperationCanceledException error) when (!cancellationToken.IsCancellationRequested)
        {
            _report($"Player {player.PlayerId} skipped an automatic turn in {player.GameId}.", error);
            return null;
        }
        catch (Exception error) when (error is not (OperationCanceledException or PlayerProgramException
            or ProgramSandboxUnavailableException or InvalidOperationException or UnauthorizedAccessException
            or KeyNotFoundException or OutOfMemoryException))
        {
            _report($"Unexpected program runtime failure for {player.PlayerId} in {player.GameId}.", error);
            return null;
        }
    }

    public bool Dispatch(PlayerIdentity player, ProgramOrder? order) => dispatcher.Dispatch(player, order);
}
