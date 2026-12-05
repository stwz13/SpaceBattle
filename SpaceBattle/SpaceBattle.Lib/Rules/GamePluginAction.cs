namespace SpaceBattle.Lib;

/// <summary>Exposes a selectable macro with an allowlist of complete, player-safe steps.</summary>
public sealed class GamePluginAction(string name, IEnumerable<string> defaultSteps, IEnumerable<string> allowedSteps, bool fixedSequence = false)
{
    public string Name { get; } = !string.IsNullOrWhiteSpace(name) ? name : throw new ArgumentException("Expected action name.", nameof(name));
    public IReadOnlyList<string> DefaultSteps { get; } = Array.AsReadOnly(
        (defaultSteps ?? throw new ArgumentNullException(nameof(defaultSteps))).ToArray());
    public IReadOnlyList<string> AllowedSteps { get; } = Array.AsReadOnly(
        (allowedSteps ?? throw new ArgumentNullException(nameof(allowedSteps))).Distinct(StringComparer.Ordinal).ToArray());
    public bool FixedSequence { get; } = fixedSequence;

    public FleetContextOrder? ContextOrder { get; init; }

    internal bool Accepts(IReadOnlyList<string> steps) => FixedSequence
        ? DefaultSteps.SequenceEqual(steps, StringComparer.Ordinal) : steps.All(AllowedSteps.Contains);
}
