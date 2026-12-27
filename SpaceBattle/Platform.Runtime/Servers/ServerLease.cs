namespace Platform.Runtime;

/// <summary>Lifecycle calls control an application's attachment, never the lifetime of shared workers.</summary>
internal sealed class ServerLease(IServer owner) : IServer
{
    private int _state;
    public bool IsRunning => Volatile.Read(ref _state) == 1 && owner.IsRunning;
    public void Start()
    {
        owner.EnsureRunning();
        if (Interlocked.CompareExchange(ref _state, 1, 0) != 0)
            throw new InvalidOperationException("Application already started or closed.");
    }
    public void EnsureRunning()
    {
        if (!IsRunning) throw new InvalidOperationException("Application is not running.");
    }
    public Task SoftStop()
    {
        Interlocked.Exchange(ref _state, 2);
        return Task.CompletedTask;
    }
    public Task HardStop() => SoftStop();
    public int ThreadCount => owner.ThreadCount;
    public IReadOnlyList<(string Id, IServerThread Thread, Task? Completion)> Threads => owner.Threads;
    public IServerThread AddThread() { EnsureRunning(); return owner.AddThread(); }
    public Task RemoveThread(string id, Func<IServerThread, Task> evacuate)
    {
        EnsureRunning();
        return owner.RemoveThread(id, evacuate);
    }
    public void StopThread(IServerThread thread) { EnsureRunning(); owner.StopThread(thread); }
}
