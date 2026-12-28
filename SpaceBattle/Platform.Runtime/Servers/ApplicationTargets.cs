using System.Collections.Concurrent;

namespace Platform.Runtime;

internal sealed class ApplicationTargets(IServerThreadCatalog workers, Func<string, IServerThread> route,
    IWorkAdmission lifetime, ICommandReceiver receiver) : ITargetCatalog, ITargetControl
{
    private readonly ConcurrentDictionary<IServerThread, ApplicationTarget> _targets =
        new(ReferenceEqualityComparer.Instance);

    private ApplicationTarget Target(IServerThread worker) =>
        _targets.GetOrAdd(worker, current => new ApplicationTarget(current, lifetime, receiver));

    public int ThreadCount => workers.Threads.Count;
    public IReadOnlyList<(string Id, ICommandTarget Thread, Task? Completion)> Targets =>
        workers.Threads.Select(entry => (entry.Id, (ICommandTarget)Target(entry.Thread),
            lifetime.Completion.IsCompleted ? lifetime.Completion : entry.Completion)).ToArray();

    public ICommandTarget Find(string key) => Target(route(key));
    public void StopTarget(ICommandTarget target) =>
        _targets.Values.Single(item => ReferenceEquals(item, target)).Disable();
}
