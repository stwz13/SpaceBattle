using System.Net;
using System.Text;

namespace Adapters.Execution;

public sealed record RegistryCall(Address Address, string? Expected = null, Journal? Proposed = null);
public sealed record RegistryRead(string Revision, Journal? Current);

/// <summary>Optimistic transactions for trusted workers. Every save compares the full revision, including ownership.</summary>
public sealed class RemoteStore(HttpClient client) : IJournalStore
{
    public bool Durable => true;
    public T Transact<T>(Address address, Func<Journal?, (T Result, Journal? Save)> action)
    {
        foreach (var attempt in Enumerable.Range(1, 8))
        {
            var snapshot = Exchange(new(address)) ?? throw new IOException();
            var change = action(snapshot.Current);
            if (change.Save == null || Exchange(new(address, snapshot.Revision, change.Save)) != null) return change.Result;
        }
        throw new IOException("Registry contention.");
    }

    private RegistryRead? Exchange(RegistryCall call)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, client.BaseAddress)
            {
                Content = new StringContent(Wire.Write(call), Encoding.UTF8, "application/json")
            };
            using var response = client.Send(request);
            if (response.StatusCode == HttpStatusCode.Conflict) return null;
            response.EnsureSuccessStatusCode();
            return Wire.Read<RegistryRead>(response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
        {
            throw new IOException("Registry unavailable.", error);
        }
    }
}
