namespace SpaceBattle.Lib;

public sealed record WorldOptions
{
    public string[] Games { get; set; } = [];
    public Dictionary<string, string[]> ItemKinds { get; set; } = [];
    public string? ItemKindDefinitionsPath { get; set; }
    public Dictionary<string, string[]> OptionalItemProperties { get; set; } = [];

    internal WorldOptions Copy() => this with
    {
        Games = Games.ToArray(),
        ItemKinds = ItemKinds.ToDictionary(x => x.Key, x => x.Value.ToArray(), ItemKinds.Comparer),
        ItemKindDefinitionsPath = ItemKindDefinitionsPath,
        OptionalItemProperties = OptionalItemProperties.ToDictionary(x => x.Key, x => x.Value.ToArray(), OptionalItemProperties.Comparer)
    };
}
