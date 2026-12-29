using Platform.Contracts;
using System.Reflection;

namespace Platform.Runtime;

internal sealed class Registration(string module, List<Provider> providers, ILifetimePolicy lifetimes) : IModuleRegistration
{
    public void Provide<T, TImplementation>(Lifetime lifetime, int version = 1, bool multiple = false)
        where T : class where TImplementation : class, T
    {
        Add(typeof(T), typeof(TImplementation), lifetime, version, multiple, null);
    }

    public void ProvideFactory<T, TImplementation>(Func<TImplementation> factory, Lifetime lifetime,
        int version = 1, bool multiple = false) where T : class where TImplementation : class, T
    {
        ArgumentNullException.ThrowIfNull(factory);
        Add(typeof(T), typeof(TImplementation), lifetime, version, multiple, () => factory());
    }

    private void Add(Type contract, Type implementation, Lifetime lifetime, int version, bool multiple, Func<object>? factory)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(version);
        if (!lifetimes.Supports(lifetime)) throw new ArgumentOutOfRangeException(nameof(lifetime));
        providers.Add(new Provider(module, contract, implementation, lifetime, version, multiple, factory));
    }
}
