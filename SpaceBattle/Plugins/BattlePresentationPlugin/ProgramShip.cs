namespace SpaceBattle.Lib;

public sealed record ProgramShip(string Id, string Kind, IReadOnlyList<int>? Position, int? Direction, int? Fuel, int? Ammo)
{
    [System.Text.Json.Serialization.JsonExtensionData]
    public Dictionary<string, System.Text.Json.JsonElement> Fields { get; init; } = new();
}
