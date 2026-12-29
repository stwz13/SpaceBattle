namespace Platform.Runtime;

public interface IServerThreadRemoval
{
    Task RemoveThread(string id, Func<IServerThread, Task> evacuate);
}
