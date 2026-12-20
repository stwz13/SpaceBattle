namespace Platform.Runtime;

public interface IServerThreadRemovalExecutor
{
    Task Remove(IServerThreadMembership members, string id, Func<IServerThread, Task> evacuate);
}
