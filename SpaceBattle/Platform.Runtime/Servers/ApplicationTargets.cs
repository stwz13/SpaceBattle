namespace Platform.Runtime;

internal sealed class ApplicationTargets(IServerThreadCatalog workers, Func<string, IServerThread> route,
    IWorkAdmission lifetime, ICommandReceiver receiver) : ITargetCatalog, ITargetControl
{
    private readonly Dictionary<IServerThread, ApplicationTarget> _targets = workers.Threads.ToDictionary(
        entry => entry.Thread, entry => new ApplicationTarget(entry.Thread, lifetime, receiver));

    public int ThreadCount => _targets.Count;
    public IReadOnlyList<(string Id, ICommandTarget Thread, Task? Completion)> Targets =>
        workers.Threads.Select(entry => (entry.Id, (ICommandTarget)_targets[entry.Thread], entry.Completion)).ToArray();

    public ICommandTarget Find(string key) => _targets[route(key)];
    public void StopTarget(ICommandTarget target) =>
        _targets.Values.Single(item => ReferenceEquals(item, target)).Disable();
}
