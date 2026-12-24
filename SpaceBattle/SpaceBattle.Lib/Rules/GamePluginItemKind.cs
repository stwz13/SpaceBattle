namespace SpaceBattle.Lib;

public sealed class GamePluginItemKind(string name, IEnumerable<string> properties, bool serverManaged)
{
    public string Name { get; } = !string.IsNullOrWhiteSpace(name) ? name : throw new ArgumentException("Expected kind name.", nameof(name));
    public IReadOnlyList<string> Properties { get; } = Array.AsReadOnly(
        (properties ?? throw new ArgumentNullException(nameof(properties))).ToArray());
    public IReadOnlyList<string> Roles { get; init; } = [];
    public bool ServerManaged { get; } = serverManaged;
}
