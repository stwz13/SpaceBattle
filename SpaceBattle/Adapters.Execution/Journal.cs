using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Platform.Contracts;

namespace Adapters.Execution;

public sealed record Address(string Application, string Tenant, string Instance);
public sealed record Owner(string Node, long Generation);
public sealed record Move(Guid Id, Owner Source, string Target, long Position, string Digest);
public sealed record Message(string Subject, Request Request, string Fingerprint, Reply? Result = null, bool Delivered = false);
public sealed class Journal
{
    public required Address Address { get; init; }
    public required string Package { get; init; }
    public required Owner Owner { get; set; }
    public required string State { get; set; }
    public long Version { get; set; }
    public Move? Preparing { get; set; }
    public Dictionary<Guid, Move> Decisions { get; init; } = [];
    // Omit absent decisions so pre-upgrade journal checksums remain valid.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HashSet<Guid>? CanceledTransfers { get; set; }
    public List<Message> Entries { get; init; } = [];
    public bool Quarantined { get; set; }
}

public static class Wire
{
    private static readonly JsonSerializerOptions Options = new()
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false
    };
    public static string Write(object value) => JsonSerializer.Serialize(value, Options);
    public static object Read(string data, Type type) => JsonSerializer.Deserialize(data, type, Options) ?? throw new JsonException();
    public static T Read<T>(string data) => (T)Read(data, typeof(T));
    public static string Hash(object value) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(value, Options)));
}

public interface IJournalStore
{
    bool Durable { get; }
    /// <summary>The action may run repeatedly on contention. Keep external effects outside it.</summary>
    T Transact<T>(Address address, Func<Journal?, (T Result, Journal? Save)> action);
}

public sealed class MemoryStore : IJournalStore
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<Address, Slot> _slots = new();
    private sealed class Slot { public string? Data; }
    public bool Durable => false;
    public T Transact<T>(Address address, Func<Journal?, (T Result, Journal? Save)> action)
    {
        var slot = _slots.GetOrAdd(address, _ => new Slot());
        lock (slot)
        {
            var change = action(slot.Data == null ? null : Wire.Read<Journal>(slot.Data));
            if (change.Save != null) slot.Data = Wire.Write(change.Save);
            return change.Result;
        }
    }
}

public sealed class FileStore(string directory) : IJournalStore
{
    private readonly ICheckpointCodec _codec = new JsonCheckpoint();
    public FileStore(string directory, IJournalCodec codec) : this(directory) => _codec = codec;
    private readonly string _root = Directory.CreateDirectory(directory).FullName;
    public bool Durable => true;
    public T Transact<T>(Address address, Func<Journal?, (T Result, Journal? Save)> action)
    {
        var path = Path.Combine(_root, Wire.Hash(address));
        using var guard = Acquire(path + ".lock");
        Journal? current = null;
        try { current = Checkpoints.Unpack(_codec.Decode(File.ReadAllBytes(path))); }
        catch (FileNotFoundException) when (guard.Length == 0) { }
        var change = action(current);
        if (change.Save != null)
        {
            var canonical = Checkpoints.Pack(change.Save);
            Publish(path, _codec.Encode(canonical.ToArray()), bytes =>
            {
                var decoded = _codec.Decode(bytes);
                if (!canonical.SequenceEqual(decoded)) throw new InvalidDataException("Journal codec lost data.");
                Checkpoints.Unpack(decoded);
            });
            if (guard.Length == 0)
            {
                guard.WriteByte(1);
                guard.Flush(true);
            }
        }
        return change.Result;
    }

    internal static FileStream Acquire(string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { return File.Open(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) when (attempt < 200) { Thread.Sleep(5); }
        }
    }

    internal static void Publish(string path, byte[] bytes, Action<byte[]> validate, bool createOnly = false)
    {
        var temp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, Path.GetRandomFileName());
        var owned = false;
        try
        {
            using (var stream = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                owned = true;
                stream.Write(bytes);
                stream.Flush(true);
            }
            validate(File.ReadAllBytes(temp));
            if (!createOnly && File.Exists(path)) File.Replace(temp, path, path + ".previous");
            else File.Move(temp, path, overwrite: false);
            owned = false;
        }
        finally
        {
            if (owned) File.Delete(temp);
        }
    }
}
