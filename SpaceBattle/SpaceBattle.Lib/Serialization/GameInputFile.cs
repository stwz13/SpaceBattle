namespace SpaceBattle.Lib;

internal static class GameInputFile
{
    public static string Format(string path) => Path.GetExtension(path).TrimStart('.');

    public static IReadOnlyDictionary<string, object?> Read(string path, IGameInputFacade facade)
    {
        var format = Format(path);
        return facade.ReadDocument(File.ReadAllText(path), facade.Supports(format) ? format : null);
    }
}
