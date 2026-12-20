using System.Text.Json;

namespace SpaceBattle.Lib;

internal sealed class GeneratedCollisionCatalog(
    IReadOnlyDictionary<string, int[]> kinds, GeneratedContactTree[][] trees) : ICollisionPairDetector
{
    internal static GeneratedCollisionCatalog Default { get; } = Load(default);

    public (long X, long Y) SweepPadding { get; } = (
        (trees.SelectMany(row => row).Max(tree => Math.Max(-tree.Bounds.MinX, tree.Bounds.MaxX)) + 1) / 2,
        (trees.SelectMany(row => row).Max(tree => Math.Max(-tree.Bounds.MinY, tree.Bounds.MaxY)) + 1) / 2);

    public static GeneratedCollisionCatalog Load(JsonElement settings) =>
        Load(settings, () => typeof(GeneratedCollisionCatalog).Assembly.GetManifestResourceStream("SpaceBattle.CollisionTrees.json"));

    internal static GeneratedCollisionCatalog Load(JsonElement settings, Func<Stream?> openEmbedded)
    {
        using var stream = settings.ValueKind == JsonValueKind.Object && settings.TryGetProperty("catalogPath", out var path)
            ? File.OpenRead(Path.GetFullPath(path.GetString()!, AppContext.BaseDirectory))
            : openEmbedded()
                ?? throw new InvalidOperationException("The generated collision catalog is missing.");
        return Read(stream);
    }

    internal static GeneratedCollisionCatalog Read(Stream stream)
    {
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;
        if (root.GetProperty("version").GetInt32() != 1)
            throw new FormatException("Unsupported collision catalog version.");
        var trees = root.GetProperty("trees").EnumerateArray().Select(row =>
            row.EnumerateArray().Select(node => GeneratedContactTree.Read(node)).ToArray()).ToArray();
        if (trees.Length == 0 || trees.Any(row => row.Length != trees.Length))
            throw new FormatException("The collision catalog needs a tree for every shape pair.");
        var kinds = root.GetProperty("kinds").EnumerateObject().ToDictionary(kind => kind.Name,
            kind => kind.Value.EnumerateArray().Select(variant => variant.GetInt32()).ToArray(), StringComparer.Ordinal);
        if (kinds.Values.Any(variants => variants.Length is not (1 or 4) ||
            variants.Any(index => index < 0 || index >= trees.Length)))
            throw new FormatException("Invalid collision shape orientation mapping.");
        return new GeneratedCollisionCatalog(kinds, trees);
    }

    public decimal? FirstContact(IGameItem first, MovementSegment firstPath, IGameItem second, MovementSegment secondPath) =>
        FirstContact(Shape(first), firstPath, second, secondPath);

    internal decimal? FirstContact(int firstShape, MovementSegment firstPath, IGameItem second, MovementSegment secondPath) =>
        trees[firstShape][Shape(second)].FirstContact(GeneratedContactTree.RelativeSegment.Between(firstPath, secondPath));

    private int Shape(IGameItem item)
    {
        var kind = BattleItemProperties.Read<string>(item, SerializationDependencies.KindProperty);
        if (kind is null || !kinds.TryGetValue(kind, out var variants)) return 0;
        if (variants.Length == 1) return variants[0];
        var direction = BattleItemProperties.Read<Angle>(item, nameof(IRotating.Direction))
            ?? throw new InvalidOperationException($"Collision shape '{kind}' requires a direction.");
        return variants[((direction.Numerator + 1) / 2) % 4];
    }
}
