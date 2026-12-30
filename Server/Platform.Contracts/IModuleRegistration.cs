namespace Platform.Contracts;

public interface IModuleRegistration
{
    void Provide<T, TImplementation>(Lifetime lifetime, int version = 1, bool multiple = false)
        where T : class where TImplementation : class, T;

    /// <summary>Registers a factory with no profile dependencies; called once per declared lifetime.</summary>
    void ProvideFactory<T, TImplementation>(Func<TImplementation> factory, Lifetime lifetime,
        int version = 1, bool multiple = false) where T : class where TImplementation : class, T;
}
