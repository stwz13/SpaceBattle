using Platform.Contracts;
using System.Reflection;

namespace Platform.Runtime;

public sealed class ProfileScope : IDisposable
{
    private readonly ApplicationProfile _profile;
    private readonly ProfileScope? _parent;
    private readonly Lifetime _lifetime;
    private readonly Dictionary<Provider, object> _values = [];
    private readonly Stack<IDisposable> _owned = [];
    private bool _disposed;

    internal ProfileScope(ApplicationProfile profile, Lifetime lifetime, ProfileScope? parent)
    {
        _profile = profile;
        _parent = parent;
        _lifetime = lifetime;
        try
        {
            foreach (var entry in profile.Providers.Where(p => p.Lifetime == lifetime)) Resolve(entry);
        }
        catch (Exception failure)
        {
            try { Dispose(); }
            catch (Exception cleanup) { throw new AggregateException(failure, cleanup); }
            throw;
        }
    }

    public ProfileScope OpenInstance() => Open(Lifetime.Instance);
    public ProfileScope OpenCall() => Open(Lifetime.Call);

    private ProfileScope Open(Lifetime next)
    {
        Check();
        if ((int)next != (int)_lifetime + 1) throw new InvalidOperationException("Invalid scope order.");
        return new ProfileScope(_profile, next, this);
    }

    private void Check()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _parent?.Check();
    }

    internal bool Supports<T>(int version) =>
        _profile.Select(typeof(T), version, false, true, "command").Length == 1;

    public T Get<T>(int version = 1) where T : class
    {
        Check();
        return (T)Resolve(_profile.Select(typeof(T), version, false, false, "entry")[0]);
    }

    private object Resolve(Provider entry)
    {
        if (entry.Lifetime != _lifetime)
            return _parent?.Resolve(entry) ?? throw new InvalidOperationException("Service outside its scope.");
        if (_values.TryGetValue(entry, out var existing)) return existing;
        var constructor = entry.Constructor;
        var instance = constructor.Invoke(constructor.GetParameters().Select(Argument).ToArray());
        if (instance is IDisposable owned) _owned.Push(owned);
        _values.Add(entry, instance);
        return instance;
    }

    private object? Argument(ParameterInfo parameter)
    {
        var items = _profile.Dependencies(parameter, parameter.Name!);
        if (!parameter.ParameterType.IsSZArray) return items.Length == 0 ? parameter.DefaultValue : Resolve(items[0]);
        var array = Array.CreateInstance(parameter.ParameterType.GetElementType()!, items.Length);
        foreach (var index in Enumerable.Range(0, items.Length)) array.SetValue(Resolve(items[index]), index);
        return array;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        var errors = new List<Exception>();
        while (_owned.TryPop(out var item))
            try { item.Dispose(); } catch (Exception error) { errors.Add(error); }
        if (errors.Count != 0) throw new AggregateException(errors);
    }
}
