namespace Platform.Contracts;

public interface IModuleRegistration
{
    void Provide<T, TImplementation>(Lifetime lifetime, int version = 1, bool multiple = false)
        where T : class where TImplementation : class, T;
}
