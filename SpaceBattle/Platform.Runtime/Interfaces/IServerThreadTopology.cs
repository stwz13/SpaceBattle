namespace Platform.Runtime;

/// <summary>Owns server thread membership and routing. Server serializes calls to this contract.</summary>
public interface IServerThreadTopology
{
    int Count { get; }
    bool RemovalInProgress { get; }
    IReadOnlyList<(string Id, IServerThread Thread, Task? Completion)> Snapshot();
    IServerThread Spawn();
    IServerThread SpawnAndRun();
    void RunAll();
    Task AbortStartup() => Shutdown(thread => thread.HardStop());
    void StopThread(IServerThread thread);
    Task Shutdown(Action<IServerThread> send);
    ServerThreadMember BeginRemoval(string id);
    void RollbackRemoval(ServerThreadMember member);
    void CompleteRemoval(ServerThreadMember member);
    void EndRemoval();
}
