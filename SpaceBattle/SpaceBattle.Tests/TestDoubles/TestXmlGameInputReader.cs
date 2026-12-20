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

    private static readonly IReadOnlyDictionary<string, Func<XElement, object?>> Readers =
        new Dictionary<string, Func<XElement, object?>>
        {
            ["object"] = element => element.Elements("field").ToDictionary(field => field.Attribute("name")!.Value,
                field => Decode(field.Elements().Single()), StringComparer.Ordinal),
            ["array"] = element => element.Elements().Select(Decode).ToArray(),
            ["number"] = element => int.TryParse(element.Value, CultureInfo.InvariantCulture, out var integer)
                ? integer : new GameInputNumber(element.Value),
            ["bool"] = element => bool.Parse(element.Value),
            ["null"] = _ => null,
            ["string"] = element => element.Value
        };

    private static object? Decode(XElement element)
    {
        var read = Readers.GetValueOrDefault(element.Name.LocalName)
            ?? throw new FormatException("Unknown test input element.");
        return read(element);
    }

    private static XElement Encode(object? value)
    {
        if (value is null) return new XElement("null");
        if (value is IReadOnlyDictionary<string, object?> fields)
            return new XElement("object", fields.Select(field =>
                new XElement("field", new XAttribute("name", field.Key), Encode(field.Value))));
        if (value is IReadOnlyList<object?> items) return new XElement("array", items.Select(Encode));
        if (value is GameInputNumber number) return new XElement("number", number.Text);
        if (value is int integer) return new XElement("number", integer);
        if (value is bool boolean) return new XElement("bool", boolean);
        if (value is string text) return new XElement("string", text);
        throw new FormatException("Unsupported test input value.");
    }
}
