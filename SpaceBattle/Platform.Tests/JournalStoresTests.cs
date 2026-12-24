using Adapters.Execution;
using Platform.Contracts;

namespace Platform.Tests;

public sealed class JournalStoresTests
{
    [Fact]
    public void Additional_factory_is_selected_by_scheme_and_cannot_shadow_another_provider()
    {
        using var root = new ProfileBuilder().Add(new JournalStoresModule()).Add(new TestJournalModule()).Build().Start();
        var stores = root.Get<JournalStores>();
        Assert.IsType<MemoryStore>(stores.Open("testdb://node"));
        Assert.Throws<ArgumentException>(() => stores.Open("unknown://node"));
        Assert.Throws<ArgumentException>(() => new JournalStores([new TestJournalModule(), new TestJournalModule()]));
        using var factory = new RegistryStoreFactory();
        Assert.Throws<ArgumentException>(() => factory.Open("ftp://localhost"));
    }
}
