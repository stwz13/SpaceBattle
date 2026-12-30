using Platform.Contracts;

namespace Adapters.Execution;

internal sealed class OperationCatalog
{
    private readonly IReadOnlyDictionary<string, IOperation> _original;
    private readonly Dictionary<(string, int), IOperation> _versions = [];

    public OperationCatalog(IApplication application, IEnumerable<OperationVersion> versions)
    {
        _original = application.Operations;
        foreach (var version in versions)
        {
            ArgumentNullException.ThrowIfNull(version.Operation);
            if (version.Schema <= 1 || !_original.ContainsKey(version.Name))
                throw new InvalidOperationException("Expected a later schema for a declared operation.");
            _versions.Add((version.Name, version.Schema), version.Operation);
        }
    }

    public IOperation Resolve(Request request) =>
        (request.Schema == 1 ? _original.GetValueOrDefault(request.Name)
            : _versions.GetValueOrDefault((request.Name, request.Schema))) ?? throw new Rejection(Failure.UnknownCommand);
}
