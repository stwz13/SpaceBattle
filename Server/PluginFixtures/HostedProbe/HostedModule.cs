using Platform.Runtime;
using Platform.Contracts;

namespace HostedProbe;

public sealed class HostedModule : IApplicationModule
{
    public string Id => "server";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration)
    {
        registration.Provide<IApplicationInstance, Probe>(Lifetime.Process);
        registration.ProvideFactory<StartRequestSession, StartRequestSession>(
            () => (_, host, _) => Task.FromResult<IRequestSession>(new ProbeSession(host.Workers, default)), Lifetime.Process);
    }
}
