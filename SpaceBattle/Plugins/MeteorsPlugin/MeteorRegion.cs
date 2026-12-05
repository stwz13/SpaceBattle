using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal sealed record MeteorRegion(int LeftX, int RightX, int MinY, int MaxY, int MaxActive)
{
    public int Width => RightX - LeftX;
}
