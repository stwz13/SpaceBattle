using Adapters.Execution;
using Platform.Contracts;
using System.Text.Json.Nodes;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    private sealed class SectionCatalog(IApplication app, params StateSection[] sections) : ISectionedApplication
    {
        public IReadOnlyList<StateSection> Sections => sections;
        public Type StateType => app.StateType;
        public object Create() => app.Create();
        public void Validate(object state) => app.Validate(state);
        public IReadOnlyDictionary<string, IOperation> Operations => app.Operations;
    }

    [Fact]
    public void Section_catalog_rejects_empty_ambiguous_or_invalid_declarations()
    {
        var ledger = Assert.IsAssignableFrom<ISectionedApplication>(_root.Get<IApplication>());
        var first = ledger.Sections[0];
        void Reject(params StateSection[] sections) =>
            Assert.Throws<InvalidOperationException>(() => new ModuleSnapshots(new SectionCatalog(ledger, sections)));

        Reject();
        Reject(first, first);
        Reject(first with { Module = " " });
        Reject(first with { Name = "" });
        Reject(first with { Schema = 0 });
    }

    [Fact]
    public async Task Optional_state_may_be_absent_but_mismatched_metadata_is_rejected()
    {
        var app = Assert.IsAssignableFrom<ISectionedApplication>(_root.Get<IApplication>());
        var writer = new ModuleSnapshots(app);
        var codec = new JsonCheckpoint();
        var path = Path.Combine(_directory, "v2");
        await using var api = Start(new MemoryStore());
        await Seed(api);
        var original = api.Export("operator");
        writer.Save(path, original, codec);
        var optional = app.Sections[0] with { Name = "optional", Required = false };
        var reader = new ModuleSnapshots(new SectionCatalog(app, [.. app.Sections, optional]));
        Assert.Equal(original.State, reader.Read(path, codec).State);

        var text = File.ReadAllText(path);
        void Reject(Action<JsonNode> edit, bool sign = true)
        {
            var document = JsonNode.Parse(text)!;
            var image = document["Image"]!;
            edit(image);
            if (sign) document["Checksum"] = Wire.Hash(image);
            File.WriteAllText(path, document.ToJsonString());
            Assert.Throws<InvalidDataException>(() => reader.Read(path, codec));
        }

        Reject(image => image["Platform"] = 1);
        Reject(image => image["Position"] = 0);
        Reject(image => image["Journal"]!["State"] = "{}");
        Reject(image => image["Journal"]!["Version"] = 14, sign: false);
        Reject(image => image["Sections"]![0]!["Schema"] = 3);
        Reject(image => image["Sections"]![0]!["Required"] = false);
        Reject(image => image["Sections"]![0]!["Name"] = "unknown");
    }

    [Fact]
    public async Task Resident_is_retained_while_preparing_and_released_after_cancel()
    {
        var store = new MemoryStore();
        var starts = 0;
        Instance Create()
        {
            starts++;
            return Start(store);
        }
        await using var resident = new Resident(Create, TimeProvider.System);
        await resident.Evict(TimeSpan.Zero);
        await Seed(resident);
        await using var manager = Start(store);
        var move = manager.Prepare("operator", Guid.NewGuid(), Second.Node);
        var payment = Pay(1);
        Assert.True((await resident.Invoke("alice", payment)).Pending);
        var lookup = new Request(payment.Id, "GetOperation", "{}");
        Assert.True((await resident.Invoke("alice", lookup)).Pending);
        await resident.Evict(TimeSpan.Zero);
        manager.Cancel("operator", move.Id);
        Assert.Equal(4, (await resident.Invoke("alice", lookup)).Version);
        Assert.Equal(1, starts);
        await resident.Evict(TimeSpan.FromHours(1));
        await resident.Invoke("alice", lookup);
        Assert.Equal(1, starts);
        await resident.Evict(TimeSpan.Zero);
        Assert.Equal(4, (await resident.Invoke("alice", lookup)).Version);
        Assert.Equal(2, starts);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(-1)]
    public void Placement_rejects_invalid_margins(double margin) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Placement(1, margin));

    [Fact]
    public async Task Empty_resident_can_be_evicted_and_a_pending_entry_prevents_eviction()
    {
        var store = new MemoryStore();
        var starts = 0;
        Instance Create()
        {
            starts++;
            return Start(store);
        }

        await using var resident = new Resident(Create, TimeProvider.System);
        var unknown = new Request(Guid.NewGuid(), "Missing", "{}");
        Assert.Equal(Failure.UnknownCommand, (await resident.Invoke("alice", unknown)).Error);
        await resident.Evict(TimeSpan.Zero);
        await Seed(resident);
        Assert.Equal(2, starts);
        var request = Pay(1);
        store.Transact<bool>(Key, journal =>
        {
            journal!.Entries.Add(new Message("alice", request, Wire.Hash(request)));
            return (true, journal);
        });
        await resident.Evict(TimeSpan.Zero);
        Assert.True((await resident.Invoke("alice", request with { Name = "GetOperation" })).Pending);
        Assert.Equal(2, starts);
    }
}
