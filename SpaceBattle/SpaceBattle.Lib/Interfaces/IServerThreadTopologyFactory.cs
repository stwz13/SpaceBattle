namespace SpaceBattle.Lib;

public interface IServerThreadTopologyFactory
{
    IServerThreadTopology Create(IConsistentHashRing<IServerThread> ring, Func<IServerThread> createThread);
}
