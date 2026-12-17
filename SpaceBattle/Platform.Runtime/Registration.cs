using Platform.Contracts;
using System.Reflection;

namespace Platform.Runtime;

internal sealed class Registration(string module, List<Provider> providers) : IModuleRegistration
{
    public void Provide<T, TImplementation>(Lifetime lifetime, int version = 1, bool multiple = false)
        where T : class where TImplementation : class, T
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(version);
        if (!Enum.IsDefined(lifetime)) throw new ArgumentOutOfRangeException(nameof(lifetime));
        providers.Add(new Provider(module, typeof(T), typeof(TImplementation), lifetime, version, multiple));
    }
}
