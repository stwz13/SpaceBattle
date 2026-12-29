using Platform.Contracts;

namespace Platform.Runtime;

/// <summary>A scope may capture services from itself or its ancestors only.</summary>
public sealed class ScopeHierarchy : ILifetimePolicy
{
    private readonly Dictionary<Lifetime, Lifetime> _parents = new()
    {
        [Lifetime.Instance] = Lifetime.Process,
        [Lifetime.Call] = Lifetime.Instance
    };

    public ScopeHierarchy(params (Lifetime Parent, Lifetime Child)[] extensions)
    {
        foreach (var (parent, child) in extensions)
        {
            if (!Supports(parent) || Supports(child)) throw new ArgumentException("Invalid scope hierarchy.");
            _parents.Add(child, parent);
        }
    }

    public bool Supports(Lifetime lifetime) => lifetime == Lifetime.Process || _parents.ContainsKey(lifetime);

    public bool CanOpen(Lifetime parent, Lifetime child) =>
        _parents.TryGetValue(child, out var owner) && owner == parent;

    public bool CanDependOn(Lifetime consumer, Lifetime dependency)
    {
        while (consumer != dependency)
            if (!_parents.TryGetValue(consumer, out consumer)) return false;
        return Supports(dependency);
    }
}
