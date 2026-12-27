namespace Platform.Contracts;

public interface IServerSession : IAsyncDisposable
{
    CancellationToken Stopping { get; }
    IInstanceMaintenance ForInstance(string id);
}
