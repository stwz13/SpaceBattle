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
        lock (_instances)
        {
            if (_instances.ContainsKey(name) || !_owners.Add(address))
                throw new InvalidDataException("Duplicate instance name or address.");
            _instances.Add(name, new ApplicationInstance(maintenance, invoke));
        }
    }

    internal IDisposable Publish(string name, Address address, IRequestSession session)
    {
        Add(name, address, session.ForInstance(address.Instance), session.Invoke);
        return new Registration(() =>
        {
            lock (_instances)
            {
                _instances.Remove(name);
                _owners.Remove(address);
            }
        });
    }

    private ApplicationInstance Find(string name)
    {
        lock (_instances) return _instances[name];
    }

    public IInstanceMaintenance Control(string name) => Find(name).Maintenance;
    public Task<Reply> Invoke(string name, Request request) => Find(name).Invoke(request);

    private sealed class Registration(Action remove) : IDisposable
    {
        public void Dispose() => remove();
    }
}
