using Platform.Contracts;

namespace Adapters.Execution;

internal sealed class ReceiptQueries(IReceiptQuery[] queries)
{
    private readonly Dictionary<string, IReceiptQuery> _byName = queries.ToDictionary(q => q.Name, StringComparer.Ordinal);

    public IReceiptQuery? Find(string name) => _byName.GetValueOrDefault(name);

    public void CheckNames(IReadOnlyDictionary<string, IOperation> operations)
    {
        foreach (var name in _byName.Keys)
            if (string.IsNullOrWhiteSpace(name) || operations.ContainsKey(name))
                throw new InvalidOperationException($"Invalid or reserved receipt query name '{name}'.");
    }
}
