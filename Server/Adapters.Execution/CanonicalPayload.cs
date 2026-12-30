using Platform.Contracts;

namespace Adapters.Execution;

internal sealed class CanonicalPayload : IStateCodec, IStoredArgumentCodec
{
    public string Encode(object value) => Wire.Write(value);
    public object Decode(string data, Type type) => Wire.Read(data, type);
}
