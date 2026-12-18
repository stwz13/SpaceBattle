using Adapters.Execution;
using Adapters.Extensions;
using Platform.Contracts;
using System.Text;
using System.Text.Json;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    private sealed record Stamp(int Schema, bool Required) : ICheckpointPart
    {
        public string Name => "stamp";
        public string Module => "sample";
        public string Save(Journal source) => Wire.Hash(source.State);
        public void Restore(Journal target, string data)
        {
            if (data != Save(target)) throw new InvalidDataException();
        }
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Sections_and_offline_upgrade(bool xml)
    {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "source");
        var target = path + ".v2";
        ICheckpointCodec codec = xml ? new XmlCheckpoint() : new JsonCheckpoint();
        await using var source = Start(new MemoryStore());
        await Seed(source);
        var journal = source.Export("operator");
        var section = new { Module = journal.Package, Name = "instance", Schema = 1, Required = true, Data = journal };
        var bytes = codec.Encode(JsonSerializer.SerializeToUtf8Bytes(new { Platform = 1,
            Position = journal.Entries.Count, Section = section, Checksum = Wire.Hash(section) }));
        File.WriteAllBytes(path, bytes);
        Assert.Throws<JsonException>(() => Checkpoints.Read(path, codec));
        Checkpoints.MigrateV1(path, target, codec);
        Assert.Throws<IOException>(() => Checkpoints.MigrateV1(path, target, codec));
        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.Equal(Wire.Hash(journal), Wire.Hash(Checkpoints.Read(target, codec)));
        var stamp = new Stamp(1, true);
        Assert.Throws<ArgumentException>(() => new CheckpointCatalog(stamp, stamp));
        Assert.Throws<ArgumentException>(() => new CheckpointCatalog(new Stamp(0, true)));
        var catalog = new CheckpointCatalog(stamp);
        Assert.Throws<InvalidDataException>(() => Checkpoints.Read(target, codec, catalog));
        Checkpoints.Save(target, journal, codec, catalog);
        Assert.Throws<InvalidDataException>(() => Checkpoints.Read(target, codec));
        Assert.Throws<InvalidDataException>(() => Checkpoints.Read(target, codec, new(new Stamp(2, true))));
        await using var restored = Start(new MemoryStore());
        restored.Restore("operator", Checkpoints.Read(target, codec, catalog));
        await Balances(restored, 10000, 0);
        Checkpoints.Save(target, journal, codec, new(new Stamp(1, false)));
        Assert.Equal(journal.State, Checkpoints.Read(target, codec).State);
        var raw = Encoding.UTF8.GetString(codec.Decode(File.ReadAllBytes(target)));
        File.WriteAllBytes(target, codec.Encode(Encoding.UTF8.GetBytes(raw.Replace("stamp", "changed"))));
        Assert.Throws<InvalidDataException>(() => Checkpoints.Read(target, codec));
    }
}
