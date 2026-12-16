namespace SpaceBattle.Http;

internal sealed class TransferExpiryService(ITransferExpiry expiry, PeerTransferOptions options, TimeProvider clock) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.RequestTimeout, clock);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
                expiry.Expire();
        }
        finally { expiry.AbortPending(); }
    }
}
