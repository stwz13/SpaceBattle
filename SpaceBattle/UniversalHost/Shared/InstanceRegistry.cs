using Adapters.Execution;
using Platform.Contracts;

public sealed class InstanceRegistry
{
    private readonly Dictionary<string, ApplicationInstance> _instances = new(StringComparer.Ordinal);
    private readonly HashSet<Address> _owners = [];

    public void Add(string name, Address address, IInstanceMaintenance maintenance, Func<Request, Task<Reply>> invoke)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(maintenance);
        ArgumentNullException.ThrowIfNull(invoke);
        if (_instances.ContainsKey(name) || !_owners.Add(address))
            throw new InvalidDataException("Duplicate instance name or address.");
        _instances.Add(name, new ApplicationInstance(maintenance, invoke));
    }

    public IInstanceMaintenance Control(string name) => _instances[name].Maintenance;
    public Task<Reply> Invoke(string name, Request request) => _instances[name].Invoke(request);
}
