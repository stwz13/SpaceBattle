namespace Platform.Runtime;

public interface IServerThreadTopologyFactory
{
    IServerThreadTopology Create(IConsistentHashRing<IServerThread> ring, Func<IServerThread> createThread);
}
