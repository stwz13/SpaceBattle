namespace Platform.Runtime;

public interface IRouteLookup<out TNode>
{
    int Count { get; }
    TNode Find(string key);
}
