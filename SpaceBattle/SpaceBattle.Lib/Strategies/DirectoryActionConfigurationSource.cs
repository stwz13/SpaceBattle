namespace SpaceBattle.Lib;

public sealed class DirectoryActionConfigurationSource(string directory) : IActionConfigurationSource
{
    private readonly string _directory = directory ?? throw new ArgumentNullException(nameof(directory));

    public DirectoryActionConfigurationSource() : this(Path.Combine(AppContext.BaseDirectory, "Config")) { }

    public IEnumerable<ActionConfiguration> Read() => Directory.EnumerateFiles(_directory, "*.config")
        .OrderBy(path => path, StringComparer.Ordinal)
        .Select(path => new ActionConfiguration(Path.GetFileNameWithoutExtension(path), () => ActionConfigurationStrategy.Read(path)));
}
