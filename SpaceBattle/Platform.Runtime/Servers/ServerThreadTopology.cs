namespace Platform.Runtime;

public sealed class ServerThreadTopology : IServerThreadTopology
{
    private readonly List<ServerThreadMember> _members = [];
    private readonly IConsistentHashRing<IServerThread> _ring;
    private readonly Func<IServerThread> _createThread;
    private readonly string _prefix;
    private int _next;

    public ServerThreadTopology(IConsistentHashRing<IServerThread> ring, Func<IServerThread> createThread,
        string prefix = "Thread")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);
        _ring = ring ?? throw new ArgumentNullException(nameof(ring));
        _createThread = createThread ?? throw new ArgumentNullException(nameof(createThread));
        _prefix = prefix;
    }

    public int Count => _members.Count;
    public bool RemovalInProgress { get; private set; }

    public IReadOnlyList<(string Id, IServerThread Thread, Task? Completion)> Snapshot() =>
        _members.Select(member => (member.Id, member.Thread, member.Completion)).ToArray();

    public IServerThread Spawn() => Add().Thread;

    public IServerThread SpawnAndRun()
    {
        var member = Create();
        try
        {
            member.Completion = Start(member.Thread);
            Publish(member);
            return member.Thread;
        }
        catch (Exception failure)
        {
            try { member.Thread.HardStop(); }
            catch (Exception cleanup) { throw new AggregateException(failure, cleanup); }
            throw;
        }
    }

    public void RunAll()
    {
        foreach (var member in _members)
            member.Completion = Start(member.Thread);
    }

    private static Task Start(IServerThread thread)
    {
        var completion = thread.Start();
        if (completion.IsCompleted) throw new InvalidOperationException("Worker exited during startup.", completion.Exception);
        return completion;
    }

    public Task AbortStartup()
    {
        var created = _members.ToArray();
        _members.Clear();
        var pending = new List<Task>();
        foreach (var member in created)
        {
            try { Unroute(member); }
            catch (Exception error) { pending.Add(Task.FromException(error)); }
            try { member.Thread.HardStop(); }
            catch (Exception error) { pending.Add(Task.FromException(error)); continue; }
            if (member.Completion is { } task) pending.Add(task);
        }
        return Task.WhenAll(pending);
    }

    public void StopThread(IServerThread thread)
    {
        foreach (var member in _members.Where(member => ReferenceEquals(member.Thread, thread)))
            Unroute(member);
        thread.HardStop();
    }

    public Task Shutdown(Action<IServerThread> send)
    {
        foreach (var member in _members)
        {
            Unroute(member);
            if (member.Completion is { IsCompleted: false } && !member.Thread.IsStopping)
                send(member.Thread);
        }
        return Task.WhenAll(_members.Select(member => member.Completion).OfType<Task>().ToArray());
    }

    private ServerThreadMember Add()
    {
        var member = Create();
        _members.Add(member);
        _ring.Add(member.Id, member.Thread);
        return member;
    }

    private ServerThreadMember Create() => new($"{_prefix}-{_next++}", _createThread());

    private void Publish(ServerThreadMember member)
    {
        _ring.Add(member.Id, member.Thread);
        _members.Add(member);
    }

    private void Unroute(ServerThreadMember member) => _ring.Remove(member.Id);

    public ServerThreadMember BeginRemoval(string id)
    {
        if (RemovalInProgress)
            throw new InvalidOperationException("The server is not available for thread removal.");

        var member = _members.SingleOrDefault(candidate => candidate.Id == id)
            ?? throw new KeyNotFoundException($"Thread '{id}' was not found.");
        if (!_members.Any(other => other != member && other.Completion is { IsCompleted: false } && !other.Thread.IsStopping))
            throw new InvalidOperationException("The last server thread cannot be removed.");
        Unroute(member);
        RemovalInProgress = true;
        return member;
    }

    public void RollbackRemoval(ServerThreadMember member) => _ring.Add(member.Id, member.Thread);
    public void CompleteRemoval(ServerThreadMember member) => _members.Remove(member);
    public void EndRemoval() => RemovalInProgress = false;
}
