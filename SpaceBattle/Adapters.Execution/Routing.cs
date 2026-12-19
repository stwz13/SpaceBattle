using Platform.Contracts;

namespace Adapters.Execution;

public sealed class LocalAccess : IAccess
{
    private static readonly HashSet<Permission> Public = [Permission.Execute, Permission.Result, Permission.View];
    private static readonly HashSet<Permission> Administrative = [Permission.Export, Permission.Manage, Permission.Transfer];

    public bool Allows(string subject, Permission permission) =>
        Public.Contains(permission) || subject == "operator" && Administrative.Contains(permission);
}

public sealed class Router(Func<Owner> locate, Func<Owner, IEndpoint?> connect) : IEndpoint
{
    public async Task<Reply> Invoke(string subject, Request request, CancellationToken cancellation = default)
    {
        var owner = locate();
        var endpoint = connect(owner);
        if (endpoint == null) return new(request.Id, 0, Error: Failure.Overloaded);
        var result = await endpoint.Invoke(subject, request, cancellation);
        if (result.Error != Failure.Conflict) return result;
        var next = locate();
        if (owner == next || connect(next) is not { } target) return result;
        return await target.Invoke(subject, request, cancellation);
    }
}

public sealed class Resident(Func<Instance> create, TimeProvider clock) : IEndpoint, IAsyncDisposable
{
    private readonly object _gate = new();
    private Instance? _active;
    private int _users;
    private long _last;
    private bool _disposed;

    public async Task<Reply> Invoke(string subject, Request request, CancellationToken cancellation = default)
    {
        Instance? starting = null;
        Instance instance;
        try
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (_active == null)
                {
                    starting = create();
                    starting.Recover();
                    _active = starting;
                }
                instance = _active;
                _users++;
            }
        }
        catch (Exception failure) when (starting != null)
        {
            try { await starting.DisposeAsync().ConfigureAwait(false); }
            catch (Exception cleanup) { throw new AggregateException(failure, cleanup); }
            throw;
        }
        try { return await instance.Invoke(subject, request, cancellation); }
        finally
        {
            lock (_gate)
            {
                _users--;
                _last = clock.GetTimestamp();
            }
        }
    }

    public ValueTask Evict(TimeSpan idle)
    {
        lock (_gate)
        {
            if (_active == null || _users != 0 || clock.GetElapsedTime(_last) < idle || !_active.CanEvict())
                return ValueTask.CompletedTask;
            return Release();
        }
    }
    public ValueTask DisposeAsync()
    {
        lock (_gate)
        {
            _disposed = true;
            return Release();
        }
    }
    private ValueTask Release()
    {
        var instance = _active;
        _active = null;
        return instance?.DisposeAsync() ?? ValueTask.CompletedTask;
    }
}

public sealed partial class Instance
{
    internal bool CanEvict() => _store.Transact<bool>(_address, data =>
        (data?.Preparing == null && data?.Entries.Any(m => m.Result == null) != true, null));
}
