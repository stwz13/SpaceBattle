namespace SpaceBattle.Http;

internal sealed class TransferExpiryService(ITransferExpiry expiry, PeerTransferOptions options, TimeProvider clock) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.RequestTimeout, clock);
        try
        {
            // Cancellation interrupts the wait before this method disposes the timer.
            while (true)
            {
                await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false);
                expiry.Expire();
            }
        }
        finally { expiry.AbortPending(); }
    }
}
