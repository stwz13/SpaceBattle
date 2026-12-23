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
    private static void CheckSize(long size, int maximum)
    {
        if (size > maximum) throw new InvalidDataException();
    }

    internal static byte[] Pack(Journal journal)
    {
        var section = new Section(journal.Package, "instance", 1, true, journal);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new Document(1, journal.Entries.Count, section, Wire.Hash(section)));
        CheckSize(bytes.Length, Limit);
        return bytes;
    }
    internal static Journal Unpack(byte[] bytes)
    {
        CheckSize(bytes.Length, Limit);
        var document = Wire.Read<Document>(System.Text.Encoding.UTF8.GetString(bytes));
        var section = document.Section;
        if (document.Platform != 1 || section is not { Name: "instance", Schema: 1, Required: true } ||
            section.Module != section.Data.Package || document.Position != section.Data.Entries.Count ||
            document.Checksum != Wire.Hash(section)) throw new InvalidDataException();
        return section.Data;
    }
    internal static void SaveBytes(string path, ICheckpointCodec codec, byte[] packed, Func<byte[], Journal> read, bool createOnly = false)
    {
        CheckSize(packed.Length, Limit);
        path = SnapshotDestination.Check(path);
        using var guard = FileStore.Acquire(path + ".lock");
        if (createOnly && File.Exists(path)) throw new IOException("Destination exists.");
        var encoded = codec.Encode(packed);
        CheckSize(encoded.Length, Limit * 2);
        FileStore.Publish(path, encoded, data => read(codec.Decode(data)), createOnly);
    }

    internal static byte[] LoadBytes(string path, ICheckpointCodec codec)
    {
        CheckSize(new FileInfo(path).Length, Limit * 2);
        var data = codec.Decode(File.ReadAllBytes(path));
        CheckSize(data.Length, Limit);
        return data;
    }

    public static void Save(string path, Journal journal, ICheckpointCodec codec) =>
        SaveBytes(path, codec, Pack(journal), Unpack);

    public static Journal Read(string path, ICheckpointCodec codec) => Unpack(LoadBytes(path, codec));
}
