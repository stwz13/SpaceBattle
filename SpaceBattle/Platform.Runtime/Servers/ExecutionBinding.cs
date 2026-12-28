namespace Platform.Runtime;

/// <summary>Application facade. Physical workers and topology belong to the host.</summary>
internal sealed class ExecutionBinding(IExecutionLifetime lifetime, ITargetCatalog catalog,
    Func<string, ICommandTarget> route, Action<ICommandTarget> stop, Action<Func<IPlacementLease>> register) : IApplicationBinding
{
    public void RegisterPlacement(Func<IPlacementLease> acquire) => register(acquire);
    public ICommandTarget Find(string key) => route(key);
    public int ThreadCount => catalog.ThreadCount;
    public IReadOnlyList<(string Id, ICommandTarget Thread, Task? Completion)> Targets => catalog.Targets;
    public bool IsRunning => lifetime.IsRunning;
    public void EnsureRunning() => lifetime.EnsureRunning();
    public void Start() => lifetime.Start();
    public Task SoftStop() => lifetime.SoftStop();
    public Task HardStop() => lifetime.HardStop();
    public void StopTarget(ICommandTarget target) => stop(target);
}
