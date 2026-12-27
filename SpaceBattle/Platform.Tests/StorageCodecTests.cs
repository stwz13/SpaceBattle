using Adapters.Execution;
using Applications.Booking;
using Platform.Contracts;

namespace Platform.Tests;

public sealed class StorageCodecTests
{
    [Fact]
    public async Task Custom_payload_and_file_formats_survive_restart_snapshot_and_duplicate_delivery()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            var address = new Address("booking", "tenant", "id");
            var request = new Request(Guid.NewGuid(), "Reserve", Wire.Write(new Slot("A", new DateOnly(2030, 5, 7))));
            var file = Path.Combine(folder.FullName, "snapshot");
            for (int pass = 0; pass < 2; pass++)
            {
                await using var root = await new ProfileBuilder().Add(new ExecutionModule()).Add(new BookingModule())
                    .Add(new JournalStoresModule()).Add(new CodecModule()).Build().StartAsync();
                var store = root.Get<JournalStores>().Open(folder.FullName);
                await using var instance = new Instance(root, address, "v2", new Owner("a", 1), store, new LocalAccess());
                instance.Recover();
                var result = await instance.Invoke("alice", request);
                Assert.Null(result.Error);
                Assert.Equal(1, result.Version);
                var journal = instance.Export("operator");
                Assert.StartsWith("v2:", journal.State);
                Assert.StartsWith("v2:", Assert.Single(journal.Entries).Request.Arguments);
                var snapshots = new ModuleSnapshots(root.Get<IApplication>(), root.Get<IStateCodec>());
                snapshots.Save(file, journal, new JsonCheckpoint());
                var restored = snapshots.Read(file, new JsonCheckpoint());
                instance.ValidateSnapshot("operator", restored);
                Assert.Equal(journal.State, restored.State);
                var list = await instance.Invoke("alice", new Request(Guid.NewGuid(), "MyBookings", "{}"));
                Assert.Single(Wire.Read<Slot[]>(list.Value!));
            }
            var invalid = new FileStore(folder.FullName, new BrokenJournalCodec());
            var target = new Address("other", "tenant", "id");
            Assert.Throws<InvalidDataException>(() => invalid.Transact<int>(target, _ =>
                (1, new Journal { Address = target, Owner = new Owner("a", 1), Package = "v2", State = "{}" })));
            Assert.False(File.Exists(Path.Combine(folder.FullName, Wire.Hash(target))));
        }
        finally { folder.Delete(true); }
    }
}
