using Platform.Contracts;

namespace Platform.Runtime;

public static class CheckpointFiles
{
    public const int Limit = 32 * 1024 * 1024;
    public static void CheckSize(long size, int maximum)
    {
        if (size > maximum) throw new InvalidDataException();
    }

    public static void SaveBytes(string path, ICheckpointCodec codec, byte[] packed, Action<byte[]> read, bool createOnly = false)
    {
        CheckSize(packed.Length, Limit);
        path = SnapshotDestination.Check(path);
        using var guard = AtomicFiles.Acquire(path + ".lock");
        if (createOnly && File.Exists(path)) throw new IOException("Destination exists.");
        var encoded = codec.Encode(packed);
        CheckSize(encoded.Length, Limit * 2);
        AtomicFiles.Publish(path, encoded, data => read(codec.Decode(data)), createOnly);
    }

    public static byte[] LoadBytes(string path, ICheckpointCodec codec)
    {
        CheckSize(new FileInfo(path).Length, Limit * 2);
        var data = codec.Decode(File.ReadAllBytes(path));
        CheckSize(data.Length, Limit);
        return data;
    }

}
