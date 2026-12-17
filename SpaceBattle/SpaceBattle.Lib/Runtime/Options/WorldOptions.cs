namespace SpaceBattle.Lib;

public sealed class WorldOptions
{
    public string[] Games { get; set; } = [];
    public Dictionary<string, string[]> ItemKinds { get; set; } = [];
    public string? ItemKindDefinitionsPath { get; set; }
    public Dictionary<string, string[]> OptionalItemProperties { get; set; } = [];
}
