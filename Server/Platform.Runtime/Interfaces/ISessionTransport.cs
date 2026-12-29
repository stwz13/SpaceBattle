using Platform.Contracts;

namespace Platform.Runtime;

public interface ISessionTransport<in TAccess>
{
    Task<IAsyncDisposable> OpenAsync(TAccess access, string[] arguments);
}

/// <summary>Maintenance access without ownership of the session or worker pool.</summary>
public sealed record SessionAccess(CancellationToken Stopping, Func<string, IInstanceMaintenance> ForInstance);
