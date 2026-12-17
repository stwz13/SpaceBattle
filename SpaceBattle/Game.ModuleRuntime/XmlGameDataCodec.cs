using System.Runtime.Serialization;
using System.Xml;

namespace SpaceBattle.Modules;

public sealed class XmlGameDataCodec : IGameDataCodec
{
    public T Read<T>(string document) where T : notnull
    {
        using var input = new StringReader(document);
        using var reader = XmlReader.Create(input, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        try
        {
            var value = new DataContractSerializer(typeof(T)).ReadObject(reader);
            reader.MoveToContent();
            return value is T result ? result : throw new FormatException("Missing game data.");
        }
        catch (Exception error) when (error is SerializationException or XmlException)
        {
            throw new FormatException("Invalid XML game data.", error);
        }
    }

    public string Write<T>(T value) where T : notnull
    {
        using var output = new StringWriter();
        using (var writer = XmlWriter.Create(output, new XmlWriterSettings { OmitXmlDeclaration = true }))
            new DataContractSerializer(typeof(T)).WriteObject(writer, value);
        return output.ToString();
    }
}
