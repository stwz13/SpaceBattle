using System.Text.Json;

namespace SpaceBattle.Lib;

public readonly record struct CollisionContext(
    IGameItem First, IGameItem Second, MovementSegment FirstPath, MovementSegment SecondPath, decimal Time)
{
    public CollisionContext Reverse() => new(Second, First, SecondPath, FirstPath, Time);
}

public delegate ICommand CollisionEffect(IGamePluginServices services, CollisionContext contact);
public delegate IEnumerable<CollisionContext> CollisionRecipients(CollisionContext contact);

public abstract record CollisionEffectFactory(string Name, object Parameters,
    Func<JsonElement, CollisionEffect> Create) : IGameRuleComponent
{
    public string Category => "collision.effect";
}

public abstract record CollisionSelector(string Name, CollisionRecipients Select) : IGameRuleComponent
{
    public string Category => "collision.selector";
    public object Parameters => new { };
}

public abstract record CollisionCondition(string Name, Func<IGameItem, IGameItem, bool> Matches) : IGameRuleComponent
{
    public string Category => "collision.condition";
    public object Parameters => new { };
}

/// <summary>Lifecycle and default impact for a participant owned by a mechanic.</summary>
public abstract record CollisionParticipant(string Name, Func<IGamePluginServices, ContactPolicy> Create) : IGameRuleComponent
{
    public string Category => "collision.participant";
    public object Parameters => new { };
}

public sealed record ContactPolicy(Func<IGameItem, bool> Owns, Func<IGameItem, bool> IsActive,
    Func<IGameItem, IGameItem, bool> Allows, Func<IGameItem, bool> DefaultTarget,
    Func<IGameItem, IGameItem, ICommand> Standard, Action<IGameItem> Retire);

public static class CollisionRules
{
    public const string Parameter = "Collisions.Rules";
    public static GamePluginService<ICollisionReaction> Profile { get; } =
        GamePluginService<ICollisionReaction>.Declare("Plugins.Collisions.Program");

    public static int Positive(JsonElement options, string name)
    {
        if (options.ValueKind == JsonValueKind.Undefined) return 1;
        if (options.ValueKind != JsonValueKind.Object || options.EnumerateObject().Count() != 1 ||
            !options.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt32(out var number) || number <= 0)
            throw new ArgumentException($"Expected a positive integer '{name}'.");
        return number;
    }

    public static ICommand Hit(IGamePluginServices services, IGameItem source, IGameItem target) =>
        services.Resolve<ICommand>("Context.Hit", new CommandContext(new Dictionary<string, IGameItem>
        {
            ["Source"] = source, ["Target"] = target
        }));

    public static ICommand Destroy(IGamePluginServices services, IGameItem item) =>
        CollisionPropertyWrite.Prepare(item, nameof(IDestructible.Destroyed),
            BattleItemProperties.IsDestroyed(item), true, services.Undo);
}
