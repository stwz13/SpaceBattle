using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class TestXmlGameInputReader : IGameInputFormatReader
{
    public string Format => "testxml";

    public IReadOnlyDictionary<string, object?> Read(string content)
    {
        try
        {
            return Decode(XElement.Parse(content)) as IReadOnlyDictionary<string, object?>
                ?? throw new FormatException("Expected an XML input object.");
        }
        catch (XmlException error) { throw new FormatException("Invalid XML game input.", error); }
    }

    public static string Write(IReadOnlyDictionary<string, object?> content) => Encode(content).ToString();

    private static object? Decode(XElement element) => element.Name.LocalName switch
    {
        "object" => element.Elements("field").ToDictionary(field => field.Attribute("name")!.Value,
            field => Decode(field.Elements().Single()), StringComparer.Ordinal),
        "array" => element.Elements().Select(Decode).ToArray(),
        "number" when int.TryParse(element.Value, CultureInfo.InvariantCulture, out var integer) => integer,
        "number" => new GameInputNumber(element.Value),
        "bool" => bool.Parse(element.Value),
        "null" => null,
        "string" => element.Value,
        _ => throw new FormatException("Unknown test input element.")
    };

    private static XElement Encode(object? value) => value switch
    {
        IReadOnlyDictionary<string, object?> fields => new XElement("object", fields.Select(field =>
            new XElement("field", new XAttribute("name", field.Key), Encode(field.Value)))),
        IReadOnlyList<object?> items => new XElement("array", items.Select(Encode)),
        GameInputNumber number => new XElement("number", number.Text),
        int integer => new XElement("number", integer),
        bool boolean => new XElement("bool", boolean),
        null => new XElement("null"),
        string text => new XElement("string", text),
        _ => throw new FormatException("Unsupported test input value.")
    };
}
