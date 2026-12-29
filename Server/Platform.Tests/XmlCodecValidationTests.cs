using Adapters.Extensions;
using Platform.Contracts;
using Platform.Runtime;
using System.Text;
using System.Xml;

namespace Platform.Tests;

public sealed class XmlCodecValidationTests
{
    [Theory]
    [InlineData("<other>AA==</other>")]
    [InlineData("<checkpoint><child /></checkpoint>")]
    [InlineData("<checkpoint version=\"1\">AA==</checkpoint>")]
    public void Xml_codec_rejects_unexpected_envelope_structure(string input)
    {
        using var scope = new ProfileBuilder().Add(new XmlModule()).Build().Start();
        var codec = scope.Get<ICheckpointCodec>();
        Assert.Throws<InvalidDataException>(() => codec.Decode(Encoding.UTF8.GetBytes(input)));
    }

    [Fact]
    public void Xml_codec_rejects_document_types_and_malformed_payloads()
    {
        using var scope = new ProfileBuilder().Add(new XmlModule()).Build().Start();
        var codec = scope.Get<ICheckpointCodec>();
        Assert.Throws<XmlException>(() => codec.Decode("<!DOCTYPE checkpoint><checkpoint />"u8.ToArray()));
        Assert.Throws<FormatException>(() => codec.Decode("<checkpoint>?</checkpoint>"u8.ToArray()));
        Assert.Equal(new byte[] { 0, 255, 13 }, codec.Decode(codec.Encode([0, 255, 13])));
    }
}
