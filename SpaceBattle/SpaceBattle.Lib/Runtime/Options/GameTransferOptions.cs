namespace SpaceBattle.Lib;

public sealed record GameTransferOptions
{
    public int BufferCapacity { get; set; } = 1024;
}
