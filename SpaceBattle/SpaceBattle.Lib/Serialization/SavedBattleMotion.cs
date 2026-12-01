namespace SpaceBattle.Lib;

internal sealed record SavedBattleMotion(IReadOnlyList<SavedMovement> Segments, IReadOnlyList<string> Active,
    IReadOnlyDictionary<string, int> ProjectileAges)
{
    public static SavedBattleMotion Empty { get; } = new([], [], new Dictionary<string, int>());
}
