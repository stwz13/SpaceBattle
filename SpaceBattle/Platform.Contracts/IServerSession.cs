namespace Platform.Contracts;

public interface IServerSession : IAsyncDisposable
{
    CancellationToken Stopping { get; }
    T Capability<T>(string id) where T : class =>
        ForInstance(id) as T ?? throw new KeyNotFoundException(typeof(T).Name);

    // Sessions without managed instances report an unknown address.
    IInstanceMaintenance ForInstance(string id) => throw new KeyNotFoundException(id);
}
