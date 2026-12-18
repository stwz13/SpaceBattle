namespace Platform.Contracts;

public interface IApplicationModule
{
    string Id { get; }
    int SdkVersion { get; }
    void Configure(IModuleRegistration registration);
}
