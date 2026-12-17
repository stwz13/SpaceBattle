namespace SpaceBattle.Lib;

public interface IServerThreadRemovalExecutor
{
    Task Remove(IServerThreadMembership members, string id, Func<IServerThread, Task> evacuate);
}
