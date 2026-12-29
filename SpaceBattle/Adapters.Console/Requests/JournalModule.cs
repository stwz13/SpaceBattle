using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;

internal sealed class JournalModule(Address address, string fingerprint, Owner owner,
    string data, string subject, Func<ManagementContext, Task> ready) : IApplicationModule
{
    public string Id => "host.journal";
    public int SdkVersion => 1;

    public void Configure(IModuleRegistration registration) =>
        registration.ProvideFactory<StartRequestSession, StartRequestSession>(
            () => new JournalApplication(address, fingerprint, owner, data, subject, ready).StartAsync, Lifetime.Process);
}
