using System.Text.Json;
using Platform.Contracts;

namespace Adapters.Execution;

public sealed class ModuleSnapshots
{
    private sealed record Part(string Module, string Name, int Schema, bool Required, string Data);
    private sealed record Image(int Platform, int Position, Journal Journal, Part[] Sections);
    private sealed record Document(Image Image, string Checksum);
    private readonly IApplication _application;
    private readonly Dictionary<string, StateSection> _catalog = new(StringComparer.Ordinal);

    private readonly IStateCodec _codec;

    public ModuleSnapshots(IApplication application) : this(application, new CanonicalPayload()) { }

    public ModuleSnapshots(IApplication application, IStateCodec? codec)
    {
        _codec = codec ?? new CanonicalPayload();
        _application = application;
        if (application is not ISectionedApplication module) return;
        foreach (var section in module.Sections)
        {
            if (string.IsNullOrWhiteSpace(section.Module) || string.IsNullOrWhiteSpace(section.Name) ||
                section.Schema < 1 || !_catalog.TryAdd(section.Name, section))
                throw new InvalidOperationException($"Invalid or duplicate section {section.Name}.");
        }
        if (_catalog.Count == 0) throw new InvalidOperationException("Empty section catalog.");
    }

    public void Save(string path, Journal journal, ICheckpointCodec codec, bool createOnly = false)
    {
        var data = Capture(journal);
        Platform.Runtime.CheckpointFiles.SaveBytes(path, codec, data, bytes =>
        {
            if (!data.AsSpan().SequenceEqual(bytes)) throw new InvalidDataException("Lossy checkpoint codec.");
        }, createOnly);
    }

    public byte[] Capture(Journal journal)
    {
        var copy = Wire.Read<Journal>(Wire.Write(journal));
        JournalInvariants.RequireStableOwner(copy);
        var state = _codec.Decode(copy.State, _application.StateType);
        _application.Validate(state);
        var parts = _catalog.Count == 0 ? new[] { new Part(copy.Package, "state", 1, true, copy.State) }
            : _catalog.Values.Select(section => new Part(section.Module, section.Name, section.Schema,
            section.Required, _codec.Encode(section.Capture(state)))).ToArray();
        copy.State = string.Empty;
        var image = new Image(2, copy.Entries.Count, copy, parts);
        var data = JsonSerializer.SerializeToUtf8Bytes(new Document(image, Wire.Hash(image)));
        if (Decode(data).State != journal.State) throw new InvalidDataException("Incomplete snapshot.");
        return data;
    }

    public Journal Read(string path, ICheckpointCodec codec) => Decode(Platform.Runtime.CheckpointFiles.LoadBytes(path, codec));

    public Journal Decode(byte[] bytes)
    {
        var document = Wire.Read<Document>(System.Text.Encoding.UTF8.GetString(bytes));
        var image = document.Image;
        if (image.Platform != 2 || image.Position != image.Journal.Entries.Count ||
            image.Journal.State != string.Empty || document.Checksum != Wire.Hash(image))
            throw new InvalidDataException("Invalid snapshot header or checksum.");
        image.Journal.State = _catalog.Count == 0 ? ReadSingleState(image) : ReadSections(image);
        return image.Journal;
    }

    private string ReadSingleState(Image image)
    {
        if (image.Sections is not [{ Name: "state", Schema: 1, Required: true } part] || part.Module != image.Journal.Package)
            throw new InvalidDataException();
        _application.Validate(_codec.Decode(part.Data, _application.StateType));
        return part.Data;
    }

    private string ReadSections(Image image)
    {
        var parts = new Dictionary<string, Part>(StringComparer.Ordinal);
        foreach (var part in image.Sections)
        {
            if (part == null || !parts.TryAdd(part.Name, part) || part.Required && !_catalog.ContainsKey(part.Name))
                throw new InvalidDataException($"Unsupported section {part?.Name}.");
        }
        var state = _application.Create();
        foreach (var section in _catalog.Values)
        {
            var part = parts.GetValueOrDefault(section.Name);
            if (part is null && !section.Required) continue;
            if (part is null) throw new InvalidDataException($"Missing section {section.Name}.");
            if (part.Module != section.Module || part.Schema != section.Schema || part.Required != section.Required)
                throw new InvalidDataException($"Incompatible section {part.Name}.");
            section.Restore(state, _codec.Decode(part.Data, section.DataType));
        }
        _application.Validate(state);
        return _codec.Encode(state);
    }
}
