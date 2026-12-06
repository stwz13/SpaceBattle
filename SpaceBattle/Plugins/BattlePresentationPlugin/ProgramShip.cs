namespace SpaceBattle.Lib;

public sealed record ProgramShip(string Id, string Kind, IReadOnlyList<int>? Position, int? Direction, int? Fuel, int? Ammo);
