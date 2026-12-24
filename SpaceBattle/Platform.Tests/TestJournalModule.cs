using Adapters.Execution;
using Platform.Contracts;

namespace Platform.Tests;

public sealed class TestJournalModule : IJournalStoreFactory, IApplicationModule
{
    public string Id => "test.journal";
    public int SdkVersion => 1;
    public IEnumerable<string> Schemes => ["testdb"];
    public IJournalStore Open(string location) => new MemoryStore();
    public void Configure(IModuleRegistration registration) =>
        registration.Provide<IJournalStoreFactory, TestJournalModule>(Lifetime.Process, multiple: true);
}
