namespace SpaceBattle.Lib;

/// <summary>Selects the configured action for objects that move automatically on each world tick.</summary>
public sealed class WorldMovementRule(string action, Func<IGameItem, bool> applies, Action<IGameItem>? onFailure = null)
{
    public string Action { get; } = !string.IsNullOrWhiteSpace(action)
        ? action : throw new ArgumentException("A movement action is required.", nameof(action));
    public Func<IGameItem, bool> Applies { get; } = applies ?? throw new ArgumentNullException(nameof(applies));
    public Action<IGameItem>? OnFailure { get; } = onFailure;
}
