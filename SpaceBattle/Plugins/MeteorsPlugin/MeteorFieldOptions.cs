using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

public sealed class MeteorFieldOptions
{
    public int LeftX { get; set; }
    public int RightX { get; set; }
    public int MinY { get; set; }
    public int MaxY { get; set; }
    public int MaxActive { get; set; }

    internal MeteorRegion Read()
    {
        var width = (long)RightX - LeftX;
        if (width is <= 0 or > int.MaxValue || MinY > MaxY || MaxActive < 1)
            throw new ArgumentException("Invalid server configuration for the meteor field.");
        return new MeteorRegion(LeftX, RightX, MinY, MaxY, MaxActive);
    }
}
