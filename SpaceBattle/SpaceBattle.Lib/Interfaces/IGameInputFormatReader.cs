namespace SpaceBattle.Lib;

/// <summary>Reads an object document using strings, numbers, booleans, null, arrays and nested dictionaries.</summary>
public interface IGameInputFormatReader
{
    string Format { get; }
    /// <exception cref="FormatException">The content does not represent a valid document in this format.</exception>
    IReadOnlyDictionary<string, object?> Read(string content);
}
