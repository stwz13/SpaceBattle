using Adapters.Execution;
using Platform.Contracts;

public sealed class JournalStoresModule : IApplicationModule
{
    public string Id => "host.journals";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration)
    {
        registration.Provide<IJournalStoreFactory, DirectoryStoreFactory>(Lifetime.Process, multiple: true);
        registration.Provide<IJournalStoreFactory, RegistryStoreFactory>(Lifetime.Process, multiple: true);
        registration.Provide<JournalStores, JournalStores>(Lifetime.Process);
    }
}
