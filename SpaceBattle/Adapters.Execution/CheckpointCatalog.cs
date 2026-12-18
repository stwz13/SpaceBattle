using System.Text.Json;

namespace Adapters.Execution;

public interface ICheckpointPart
{
    string Module { get; }
    string Name { get; }
    int Schema { get; }
    bool Required { get; }
    string Save(Journal source);
    void Restore(Journal target, string data);
}

public sealed class CheckpointCatalog
{
    private sealed record Part(string Module, string Name, int Schema, bool Required, string Data);
    private sealed record Manifest(int Platform, Address Address, string Package, Owner Owner,
        long Version, long Position, Part[] Sections);
    private sealed record Envelope(Manifest Content, string Checksum);
    private sealed record Routing(Move? Preparing, Dictionary<Guid, Move> Decisions, bool Quarantined);
    private sealed record Standard<T>(string Name, Func<Journal, T> Read, Action<Journal, T> Apply) : ICheckpointPart
    {
        public string Module => "platform";
        public int Schema => 1;
        public bool Required => true;
        public string Save(Journal source) => Wire.Write(Read(source)!);
        public void Restore(Journal target, string data) => Apply(target, Wire.Read<T>(data));
    }

    private readonly Dictionary<string, ICheckpointPart> _parts;

    public CheckpointCatalog(params ICheckpointPart[] modules)
    {
        ICheckpointPart[] parts = [
            new Standard<string>("state", j => j.State, (j, value) => j.State = value),
            new Standard<List<Message>>("entries", j => j.Entries, (j, value) => j.Entries.AddRange(value)),
            new Standard<Routing>("routing", j => new(j.Preparing, j.Decisions, j.Quarantined), (j, value) =>
            {
                j.Preparing = value.Preparing;
                j.Quarantined = value.Quarantined;
                foreach (var pair in value.Decisions) j.Decisions.Add(pair.Key, pair.Value);
            }),
            .. modules
        ];
        if (parts.Any(p => string.IsNullOrWhiteSpace(p.Name) || string.IsNullOrWhiteSpace(p.Module) || p.Schema < 1))
            throw new ArgumentException(nameof(modules));
        _parts = parts.ToDictionary(p => p.Name, StringComparer.Ordinal);
    }

    internal byte[] Encode(Journal journal)
    {
        var sections = _parts.Values.Select(p => new Part(p.Module, p.Name, p.Schema, p.Required, p.Save(journal))).ToArray();
        var content = new Manifest(2, journal.Address, journal.Package, journal.Owner, journal.Version, journal.Entries.Count, sections);
        return JsonSerializer.SerializeToUtf8Bytes(new Envelope(content, Wire.Hash(content)));
    }

    internal Journal Decode(byte[] bytes)
    {
        var envelope = Wire.Read<Envelope>(System.Text.Encoding.UTF8.GetString(bytes));
        var m = envelope.Content;
        if (m.Platform != 2 || m.Version < 0 || m.Position < 0 || envelope.Checksum != Wire.Hash(m))
            throw new InvalidDataException();
        var data = new Dictionary<string, Part>();
        foreach (var item in m.Sections)
        {
            if (item == null || !data.TryAdd(item.Name, item)) throw new InvalidDataException();
            if (_parts.TryGetValue(item.Name, out var part)
                ? part.Module != item.Module || part.Schema != item.Schema || part.Required != item.Required
                : item.Required) throw new InvalidDataException();
        }
        if (_parts.Values.Any(p => p.Required && !data.ContainsKey(p.Name))) throw new InvalidDataException();
        var journal = new Journal { Address = m.Address, Owner = m.Owner, Package = m.Package, Version = m.Version, State = "" };
        foreach (var part in _parts.Values)
            if (data.TryGetValue(part.Name, out var item)) part.Restore(journal, item.Data);
        if (journal.Entries.Count != m.Position) throw new InvalidDataException();
        return journal;
    }
}
