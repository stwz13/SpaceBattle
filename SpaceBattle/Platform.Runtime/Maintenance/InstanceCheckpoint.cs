using System.Security.Cryptography;
using System.Text.Json;
using Platform.Contracts;

namespace Platform.Runtime;

/// <summary>The application owns the payload and its section schemas. The host binds it to one address.</summary>
public sealed class InstanceCheckpoint(string application, string tenant, string instance, long generation = 1) : ICheckpointCodec
{
    private sealed record Image(int Version, string Application, string Tenant, string Instance, long Generation, byte[] Payload);
    private sealed record Envelope(Image Image, string Checksum);

    private static string Digest(Image image) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(image)));

    public byte[] Encode(byte[] data)
    {
        var image = new Image(1, application, tenant, instance, generation, data);
        return JsonSerializer.SerializeToUtf8Bytes(new Envelope(image, Digest(image)));
    }

    public byte[] Decode(byte[] data)
    {
        var envelope = JsonSerializer.Deserialize<Envelope>(data) ?? throw new InvalidDataException("Missing checkpoint.");
        var image = envelope.Image;
        if (image == null || image.Version != 1 || image.Payload == null ||
            image.Application != application || image.Tenant != tenant || image.Instance != instance || image.Generation != generation ||
            Digest(image) != envelope.Checksum)
            throw new InvalidDataException("Invalid checkpoint version, address or checksum.");
        return image.Payload;
    }
}
