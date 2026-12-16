namespace SpaceBattle.Lib;

public static class GameInputDocuments
{
    /// <summary>Use the registered extension reader, falling back to the facade default for unknown extensions.</summary>
    public static IReadOnlyDictionary<string, object?> ReadDocumentFile(this IGameInputFacade input, string path)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return GameInputFile.Read(path, input);
    }
}
