using Adapters.Execution;
using Platform.Contracts;

namespace Platform.Tests;

internal sealed class CodecModule : IApplicationModule, IStateCodec, IStoredArgumentCodec, IJournalCodec
{
    public string Id => "test.codecs";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration)
    {
        registration.ProvideFactory<IStateCodec, CodecModule>(() => this, Lifetime.Process);
        registration.ProvideFactory<IStoredArgumentCodec, CodecModule>(() => this, Lifetime.Process);
        registration.ProvideFactory<IJournalCodec, CodecModule>(() => this, Lifetime.Process);
    }
    public string Encode(object value) => "v2:" + Wire.Write(value);
    public object Decode(string data, Type type) => Wire.Read(data[3..], type);
    public byte[] Encode(byte[] data) => [42, .. data];
    public byte[] Decode(byte[] data) => data[1..];
}
