namespace SpaceBattle.Lib;

public static class ActionConfigurationStrategy
{
    public static Func<object[], object> Create(string path) => _ => Read(path);

    internal static string[] Read(string path) =>
        File.ReadAllLines(path)
            .Select(line => line.Split('#')[0])
            .SelectMany(line => line.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .ToArray();
}
