using System.Net;
using System.Threading.RateLimiting;

namespace SpaceBattle.Plugins.PlayerMatchmaking;

internal sealed class CredentialRateLimit : IDisposable
{
    private readonly PartitionedRateLimiter<IPAddress> _attempts =
        PartitionedRateLimiter.Create<IPAddress, IPAddress>(address =>
            RateLimitPartition.GetFixedWindowLimiter(address.MapToIPv6(), _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1)
            }));
    private readonly ConcurrencyLimiter _workers = new(new ConcurrencyLimiterOptions { PermitLimit = 4 });

    public RateLimitLease AcquireAttempt(IPAddress? address) => _attempts.AttemptAcquire(address ?? IPAddress.None);
    public RateLimitLease AcquireWorker() => _workers.AttemptAcquire();

    public void Dispose()
    {
        _attempts.Dispose();
        _workers.Dispose();
    }
}
