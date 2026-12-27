using Platform.Contracts;

namespace Platform.Tests;

internal sealed class BrokenJournalCodec : IJournalCodec
{
    public byte[] Encode(byte[] data) => [];
    public byte[] Decode(byte[] data) => data;
}
