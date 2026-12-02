using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal sealed class SnapshotDocumentFormat
{
    private const string Prefix = "#!spacebattle-format ";
    private readonly string _format;
    private readonly IGameSnapshotFormatWriter _writer;

    public SnapshotDocumentFormat(IGameSnapshotFormatWriter writer, IGameInputFacade input)
    {
        _format = writer.Format;
        if (string.IsNullOrWhiteSpace(_format) || _format.Any(char.IsWhiteSpace) || !input.Supports(_format))
            throw new ArgumentException("The snapshot writer requires a reader for the same format.", nameof(writer));
        _writer = writer;
    }

    public string Write(JsonObject document)
    {
        var fields = JsonGameInputReader.ReadObject(JsonSerializer.SerializeToElement(document));
        return $"{Prefix}{_format}\n{_writer.Write(fields)}";
    }

    public static (string? Format, string Body) Read(string content)
    {
        if (!content.StartsWith(Prefix, StringComparison.Ordinal))
            return (null, content);
        var newline = content.IndexOf('\n');
        if (newline < 0) throw new FormatException("The snapshot format header must end with a newline.");
        return (content[Prefix.Length..newline].Trim(), content[(newline + 1)..]);
    }
}
