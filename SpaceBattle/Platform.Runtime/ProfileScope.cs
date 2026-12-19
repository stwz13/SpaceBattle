using Platform.Contracts;
using System.Reflection;

namespace Platform.Runtime;

public sealed class ProfileScope : IDisposable, IAsyncDisposable
{
    private readonly ApplicationProfile _profile;
    private readonly ProfileScope? _parent;
    private readonly Lifetime _lifetime;
    private readonly Dictionary<Provider, object> _values = [];
    private readonly ScopeResources _resources = new();

    private ProfileScope(ApplicationProfile profile, Lifetime lifetime, ProfileScope? parent)
    {
        _profile = profile;
        _parent = parent;
        _lifetime = lifetime;
    }

    internal static ProfileScope Create(ApplicationProfile profile, Lifetime lifetime, ProfileScope? parent)
    {
        if (profile.Providers.Any(p => p.Lifetime == lifetime && typeof(IAsyncDisposable).IsAssignableFrom(p.Implementation)
            && !typeof(IDisposable).IsAssignableFrom(p.Implementation)))
            throw new InvalidOperationException("Use asynchronous activation for async-only resources.");
        var scope = new ProfileScope(profile, lifetime, parent);
        try { return scope.Activate(); }
        catch (Exception failure)
        {
            try { scope.Dispose(); }
            catch (Exception cleanup) { throw new AggregateException(failure, cleanup); }
            throw;
        }
    }

    internal static async ValueTask<ProfileScope> CreateAsync(ApplicationProfile profile, Lifetime lifetime, ProfileScope? parent)
    {
        var scope = new ProfileScope(profile, lifetime, parent);
        try { return scope.Activate(); }
        catch (Exception failure)
        {
            try { await scope.DisposeAsync().ConfigureAwait(false); }
            catch (Exception cleanup) { throw new AggregateException(failure, cleanup); }
            throw;
        }
    }

    private ProfileScope Activate()
    {
        foreach (var entry in _profile.Providers.Where(p => p.Lifetime == _lifetime)) Resolve(entry);
        return this;
    }

    public ValueTask<ProfileScope> OpenInstanceAsync() => OpenAsync(Lifetime.Instance);
    public ValueTask<ProfileScope> OpenCallAsync() => OpenAsync(Lifetime.Call);
    private ValueTask<ProfileScope> OpenAsync(Lifetime next)
    {
        Validate(next);
        return CreateAsync(_profile, next, this);
    }

    public ProfileScope OpenInstance() => Open(Lifetime.Instance);
    public ProfileScope OpenCall() => Open(Lifetime.Call);

    private ProfileScope Open(Lifetime next)
    {
        Validate(next);
        return Create(_profile, next, this);
    }

    private void Validate(Lifetime next)
    {
        Check();
        if ((int)next != (int)_lifetime + 1) throw new InvalidOperationException("Invalid scope order.");
    }

    private void Check()
    {
        ObjectDisposedException.ThrowIf(_resources.Closing, this);
        _parent?.Check();
    }

    internal void RequireEntry<T>(int? version, string application)
    {
        Check();
        var versions = _profile.Providers.Where(p => p.Contract == typeof(T))
            .Select(p => p.Version).Distinct().ToArray();
        if (version is { } requested) versions = [requested];
        if (versions.Length == 0)
            throw new InvalidOperationException($"{application} requires a registered {typeof(T)}.");
        foreach (var number in versions) _profile.Select(typeof(T), number, false, false, application);
    }

    internal bool Supports<T>(int version) =>
        _profile.Select(typeof(T), version, false, true, "command").Length == 1;

    public T Get<T>(int version = 1) where T : class
    {
        Check();
        return (T)Resolve(_profile.Select(typeof(T), version, false, false, "entry")[0]);
    }

    public T? GetOptional<T>(int version = 1) where T : class
    {
        Check();
        var providers = _profile.Select(typeof(T), version, false, true, "entry");
        return providers.Length == 0 ? null : (T)Resolve(providers[0]);
    }

    public IReadOnlyList<T> GetAll<T>(int version = 1) where T : class
    {
        Check();
        return _profile.Select(typeof(T), version, true, true, "entry").Select(entry => (T)Resolve(entry)).ToArray();
    }

    private object Resolve(Provider entry)
    {
        if (entry.Lifetime != _lifetime)
            return _parent?.Resolve(entry) ?? throw new InvalidOperationException("Service outside its scope.");
        if (_values.TryGetValue(entry, out var existing)) return existing;
        var instance = _profile.Plan(entry).Create(Resolve);
        _resources.Own(instance);
        _values.Add(entry, instance);
        return instance;
    }

    public ValueTask DisposeAsync() => new(_resources.Close(true));
    public void Dispose() => _resources.Close(false).GetAwaiter().GetResult();
}
