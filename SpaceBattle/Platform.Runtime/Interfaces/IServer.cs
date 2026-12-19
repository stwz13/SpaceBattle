namespace Platform.Runtime;

public interface IServer : IServerLifecycle, IServerThreads, IServerAvailability, IServerThreadRemoval, IServerThreadControl, IServerThreadCatalog
{
}
