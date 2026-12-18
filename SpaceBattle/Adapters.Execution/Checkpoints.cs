using System.Text.Json;
using Platform.Contracts;

namespace Adapters.Execution;

public sealed class JsonCheckpoint : ICheckpointCodec
{
    public byte[] Encode(byte[] data) => data;
    public byte[] Decode(byte[] data) => data;
}

public static class Checkpoints
{
    private sealed record Section(string Module, string Name, int Schema, bool Required, Journal Data);
    private sealed record Document(int Platform, long Position, Section Section, string Checksum);
    private const int Limit = 32 * 1024 * 1024;
    internal static byte[] Pack(Journal journal)
    {
        var section = new Section(journal.Package, "instance", 1, true, journal);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new Document(1, journal.Entries.Count, section, Wire.Hash(section)));
        return bytes.Length <= Limit ? bytes : throw new InvalidDataException();
    }
    internal static Journal Unpack(byte[] bytes)
    {
        if (bytes.Length > Limit) throw new InvalidDataException();
        var document = Wire.Read<Document>(System.Text.Encoding.UTF8.GetString(bytes));
        var section = document.Section;
        if (document.Platform != 1 || section is not { Name: "instance", Schema: 1, Required: true } ||
            section.Module != section.Data.Package || document.Position != section.Data.Entries.Count ||
            document.Checksum != Wire.Hash(section)) throw new InvalidDataException();
        return section.Data;
    }
    public static void Save(string path, Journal journal, ICheckpointCodec codec, CheckpointCatalog? catalog = null)
    {
        using var guard = FileStore.Acquire(path + ".lock");
        Publish(path, journal, codec, catalog ?? new());
    }

    private static void Publish(string path, Journal journal, ICheckpointCodec codec, CheckpointCatalog catalog)
    {
        var payload = catalog.Encode(journal);
        if (payload.Length > Limit) throw new InvalidDataException();
        var encoded = codec.Encode(payload);
        if (encoded.Length > Limit * 2) throw new InvalidDataException();
        FileStore.Publish(path, encoded, data =>
        {
            if (Wire.Hash(catalog.Decode(codec.Decode(data))) != Wire.Hash(journal)) throw new InvalidDataException();
        });
    }

    public static Journal Read(string path, ICheckpointCodec codec, CheckpointCatalog? catalog = null)
    {
        var bytes = Load(path, codec);
        return (catalog ?? new()).Decode(bytes);
    }

    private static byte[] Load(string path, ICheckpointCodec codec)
    {
        if (new FileInfo(path).Length > Limit * 2) throw new InvalidDataException();
        var bytes = codec.Decode(File.ReadAllBytes(path));
        return bytes.Length <= Limit ? bytes : throw new InvalidDataException();
    }

    public static void MigrateV1(string source, string destination, ICheckpointCodec codec)
    {
        var journal = Unpack(Load(source, codec));
        using var guard = FileStore.Acquire(destination + ".lock");
        if (File.Exists(destination)) throw new IOException("Destination exists.");
        Publish(destination, journal, codec, new());
    }
}
