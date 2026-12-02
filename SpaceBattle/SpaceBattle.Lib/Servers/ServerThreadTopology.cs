namespace SpaceBattle.Lib;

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
        var member = Add();
        member.Completion = member.Thread.Start();
        return member.Thread;
    }

    public void RunAll()
    {
        foreach (var member in _members)
            member.Completion = member.Thread.Start();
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
        var member = new ServerThreadMember($"{_prefix}-{_next++}", _createThread());
        _ring.Add(member.Id, member.Thread);
        _members.Add(member);
        return member;
    }

    private void Unroute(ServerThreadMember member) => _ring.Remove(member.Id);

    public ServerThreadMember BeginRemoval(string id)
    {
        if (RemovalInProgress)
            throw new InvalidOperationException("The server is not available for thread removal.");
        if (_members.Count <= 1)
            throw new InvalidOperationException("The last server thread cannot be removed.");

        var member = _members.SingleOrDefault(candidate => candidate.Id == id)
            ?? throw new KeyNotFoundException($"Thread '{id}' was not found.");
        Unroute(member);
        RemovalInProgress = true;
        return member;
    }

    public void RollbackRemoval(ServerThreadMember member) => _ring.Add(member.Id, member.Thread);
    public void CompleteRemoval(ServerThreadMember member) => _members.Remove(member);
    public void EndRemoval() => RemovalInProgress = false;
}
