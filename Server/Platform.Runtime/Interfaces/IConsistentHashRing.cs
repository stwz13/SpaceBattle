namespace Platform.Runtime;

public interface IConsistentHashRing<TNode> : IRouteLookup<TNode>
    where TNode : class
{
    void Add(string id, TNode node);
    bool Remove(string id);
}
