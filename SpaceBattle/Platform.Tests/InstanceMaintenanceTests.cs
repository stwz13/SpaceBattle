using System.Text.Json.Nodes;
using Platform.Contracts;
using Adapters.Execution;

namespace Platform.Tests;

public sealed class InstanceMaintenanceTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory().FullName;
    public void Dispose() => Directory.Delete(_root, true);

    [Fact]
    public void Address_header_version_and_integrity_are_checked_before_activation()
    {
        var codec = new InstanceCheckpoint("module", "tenant", "id");
        var bytes = codec.Encode([1, 2]);
        Assert.Equal(new byte[] { 1, 2 }, codec.Decode(bytes));
        foreach (var wrong in new[] { new InstanceCheckpoint("module", "tenant", "id", 2), new InstanceCheckpoint("other", "tenant", "id"),
            new InstanceCheckpoint("module", "other", "id"), new InstanceCheckpoint("module", "tenant", "other") })
            Assert.Throws<InvalidDataException>(() => wrong.Decode(bytes));
        foreach (var field in new[] { "Version", "Payload" })
        {
            var root = JsonNode.Parse(bytes)!;
            root["Image"]![field] = field == "Version" ? JsonValue.Create(2) : null;
            Assert.Throws<InvalidDataException>(() => codec.Decode(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(root)));
        }
        foreach (var invalid in new[] { "null", "{}", """{"Image":{}}""" })
            Assert.Throws<InvalidDataException>(() => codec.Decode(System.Text.Encoding.UTF8.GetBytes(invalid)));
        var noData = JsonNode.Parse(bytes)!;
        noData["Image"]!["Payload"] = null;
        Assert.Throws<InvalidDataException>(() => codec.Decode(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(noData)));
        var changed = JsonNode.Parse(bytes)!;
        changed["Checksum"] = "invalid";
        Assert.Throws<InvalidDataException>(() => codec.Decode(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(changed)));
    }

    [Fact]
    public async Task Invalid_roundtrip_never_publishes_and_the_original_file_survives_a_conflict()
    {
        var path = Path.Combine(_root, "snapshot");
        static InstanceMaintenance Create(ICheckpointCodec codec) =>
            new(() => Task.FromResult<byte[]>([5]), codec, _ => Task.CompletedTask,
                (id, node) => Task.FromResult(new TransferReceipt(id, node, true)));
        await Assert.ThrowsAsync<InvalidDataException>(() => Create(new Lossy()).SaveAsync(path));
        Assert.False(File.Exists(path));
        var service = Create(new JsonCheckpoint());
        await service.SaveAsync(path);
        await Assert.ThrowsAsync<IOException>(() => service.SaveAsync(path));
        Assert.Equal(new byte[] { 5 }, File.ReadAllBytes(path));
    }

    [Fact]
    public async Task Restore_demands_management_and_an_explicit_capability()
    {
        var session = new SessionStub();
        var registry = new InstanceRegistry();
        var request = new SharedRequest("demo", "restore", Path: "unused", Hosted: true);
        var command = new RestoreInstance();
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            command.Execute(request, new InstanceAccess(session, registry, "viewer", new LocalAccess())));
        Assert.Null(session.Selected);
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            command.Execute(request, new InstanceAccess(session, registry, "operator", new LocalAccess())));
        Assert.Equal("demo", session.Selected);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => command.Execute(request, new ReadOnlyAccess()));
    }

    [Fact]
    public async Task Journal_save_rejects_a_lossy_codec_before_replacing_an_existing_snapshot()
    {
        using var root = new ProfileBuilder().Add(new ExecutionModule()).Add(new TicketsFixture.TicketsModule()).Build().Start();
        var address = new Address("tickets", "tenant", "one");
        await using var source = new Instance(root, address, "pkg", new Owner("node", 1),
            new MemoryStore(), new LocalAccess(), false);
        var request = new Request(Guid.NewGuid(), "Create", Wire.Write(new TicketsFixture.SelectTicket("A")));
        Assert.Null((await source.Invoke("alice", request)).Error);
        var path = Path.Combine(_root, "journal");
        var snapshots = new ModuleSnapshots(root.Get<IApplication>());
        var image = source.Export("operator");
        snapshots.Save(path, image, new JsonCheckpoint());
        var original = File.ReadAllBytes(path);

        Assert.Throws<InvalidDataException>(() => snapshots.Save(path, image, new Lossy()));

        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.Equal(image.State, snapshots.Read(path, new JsonCheckpoint()).State);
    }

    private sealed class Lossy : ICheckpointCodec
    {
        public byte[] Encode(byte[] data) => data;
        public byte[] Decode(byte[] data) => [];
    }

    private sealed class ReadOnlyAccess : IInstanceAccess
    {
        public IInstanceMaintenance Maintenance(SharedRequest target) => throw new KeyNotFoundException();
        public Task<Reply> Invoke(string target, Request request) => Task.FromResult(new Reply(request.Id, 0));
    }
}
