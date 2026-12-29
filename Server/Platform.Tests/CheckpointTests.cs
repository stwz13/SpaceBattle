using Adapters.Execution;
using Adapters.Extensions;
using Platform.Contracts;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    private sealed class Plain(IApplication inner) : IApplication
    {
        public Type StateType => inner.StateType;
        public object Create() => inner.Create();
        public void Validate(object state) => inner.Validate(state);
        public IReadOnlyDictionary<string, IOperation> Operations => inner.Operations;
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Offline_upgrade_preserves_source_and_validates_sections(bool xml)
    {
        var path = Path.Combine(_directory, "source");
        var target = path + ".v2";
        ICheckpointCodec codec = xml ? new XmlCheckpoint() : new JsonCheckpoint();
        await using var source = Start(new MemoryStore());
        await Seed(source);
        var journal = source.Export("operator");
        Checkpoints.Save(path, journal, codec);
        var bytes = File.ReadAllBytes(path);
        var app = _root.Get<IApplication>();
        foreach (var reader in new[] { new ModuleSnapshots(new Plain(app)), new ModuleSnapshots(app) })
        {
            Assert.Throws<JsonException>(() => reader.Read(path, codec));
            var original = Checkpoints.Read(path, codec);
            source.ValidateSnapshot("operator", original);
            reader.Save(target, original, codec, true);
            Assert.Throws<IOException>(() => reader.Save(target, original, codec, true));
            Assert.Equal(bytes, File.ReadAllBytes(path));
            Assert.Equal(Wire.Hash(journal), Wire.Hash(reader.Read(target, codec)));
            var doc = JsonNode.Parse(codec.Decode(File.ReadAllBytes(target)))!;
            var image = doc["Image"]!;
            var sections = image["Sections"]!.AsArray();
            void Reject()
            {
                doc["Checksum"] = Wire.Hash(image);
                File.WriteAllBytes(target, codec.Encode(JsonSerializer.SerializeToUtf8Bytes(doc)));
                Assert.Throws<InvalidDataException>(() => reader.Read(target, codec));
            }
            sections.Add(sections[0]!.DeepClone());
            Reject();
            sections.RemoveAt(sections.Count - 1);
            sections[0]!["Module"] = "foreign";
            Reject();
            sections[0] = null;
            Reject();
            sections.Clear();
            Reject();
            File.Delete(target);
        }
    }
}
