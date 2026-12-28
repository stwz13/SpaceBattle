namespace Platform.Runtime;

public interface IRouter<TNode>
    where TNode : class
{
    TNode Route(string key);
}
