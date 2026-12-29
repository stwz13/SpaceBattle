namespace SpaceBattle.Lib;

public sealed class DirectoryActionConfigurationSource(string directory) : IActionConfigurationSource
{
    private readonly string _directory = directory ?? throw new ArgumentNullException(nameof(directory));

    public DirectoryActionConfigurationSource() : this(Path.Combine(AppContext.BaseDirectory, "Config")) { }

    public IEnumerable<ActionConfiguration> Read() => Directory.EnumerateFiles(_directory, "*.config")
        .OrderBy(path => path, StringComparer.Ordinal)
        .Select(path => new ActionConfiguration(Path.GetFileNameWithoutExtension(path), () => Read(path)));

    private static string[] Read(string path) =>
        File.ReadAllLines(path)
            .Select(line => line.Split('#')[0])
            .SelectMany(line => line.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .ToArray();
}
