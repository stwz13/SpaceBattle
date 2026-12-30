using System.Collections.Concurrent;
using Platform.Contracts;

namespace Platform.Runtime;

/// <summary>Coalesces duplicate operator requests for the lifetime of the owning session.</summary>
public sealed class TransferRequests(Func<string, string, Task> move)
{
    private sealed record Entry(string Instance, string Destination, Lazy<Task<TransferReceipt>> Result);
    private readonly ConcurrentDictionary<Guid, Entry> _requests = new();

    public async Task<TransferReceipt> Execute(string instance, Guid id, string destination)
    {
        if (id == Guid.Empty) throw new ArgumentException("A transfer id is required.");
        ArgumentException.ThrowIfNullOrWhiteSpace(destination);
        var entry = _requests.GetOrAdd(id, _ => new Entry(instance, destination, new(Run)));
        if (entry.Instance != instance || entry.Destination != destination)
            throw new InvalidOperationException("Transfer id belongs to another request.");
        try { return await entry.Result.Value.ConfigureAwait(false); }
        catch
        {
            _requests.TryRemove(new KeyValuePair<Guid, Entry>(id, entry));
            throw;
        }

        async Task<TransferReceipt> Run()
        {
            await move(instance, destination).ConfigureAwait(false);
            return new TransferReceipt(id, destination, true);
        }
    }
}
