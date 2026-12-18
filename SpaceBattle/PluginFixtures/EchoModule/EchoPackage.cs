using Platform.Contracts;

namespace EchoModule;

public sealed class EchoPackage : IApplicationModule
{
    public string Id => "echo";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration) =>
        registration.Provide<IHandler<string, string>, Echo>(Lifetime.Instance);
}
