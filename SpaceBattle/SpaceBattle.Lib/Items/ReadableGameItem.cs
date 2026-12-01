namespace SpaceBattle.Lib;

internal sealed class ReadableGameItem(IGameItem item) : IReadableGameItem
{
    public object GetProperty(string name) => item.GetProperty(name);
}
