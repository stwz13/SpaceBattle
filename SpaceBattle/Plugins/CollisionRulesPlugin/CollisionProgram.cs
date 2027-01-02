using System.Text.Json;
using System.Text.Json.Serialization;
using Platform.Runtime;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed record CollisionProgram(CompiledRule[] Rules) : ICollisionReaction
{
    internal sealed record Participant(string Kind);
    internal sealed record Match(Participant First, Participant Second, string Condition = "Any");
    internal sealed record Application(string Effect, string ApplyTo, JsonElement Parameters = default);
    internal sealed record Rule(Match Match, Application[] Effects);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict
    };

    internal static Rule[] Read(JsonElement value)
    {
        try
        {
            var rules = value.Deserialize<Rule[]>(Options) ?? throw new JsonException();
            foreach (var rule in rules)
            {
                ArgumentNullException.ThrowIfNull(rule);
                ArgumentException.ThrowIfNullOrWhiteSpace(rule.Match.First.Kind);
                ArgumentException.ThrowIfNullOrWhiteSpace(rule.Match.Second.Kind);
                if (rule.Effects.Length == 0) throw new ArgumentException("Expected collision effects.");
                foreach (var effect in rule.Effects) ArgumentNullException.ThrowIfNull(effect);
            }
            return rules;
        }
        catch (JsonException error)
        {
            throw new ArgumentException("Invalid Collisions.Rules structure.", error);
        }
    }

    public static CollisionProgram Compile(JsonElement value, IReadOnlyList<IGameRuleComponent> components)
    {
        T Find<T>(string name) where T : class, IGameRuleComponent =>
            components.OfType<T>().SingleOrDefault(component => component.Name == name)
                ?? throw new ArgumentException($"Unknown {typeof(T).Name} '{name}'.");

        CompiledEffect Bind(Application action) => new(
            Find<CollisionSelector>(action.ApplyTo).Select,
            Find<CollisionEffectFactory>(action.Effect).Create(action.Parameters));

        return new CollisionProgram(Read(value).Select(rule => new CompiledRule(
            rule.Match.First.Kind, rule.Match.Second.Kind, Find<CollisionCondition>(rule.Match.Condition),
            rule.Effects.Select(Bind).ToArray())).ToArray());
    }

    public ICommand? Select(IGamePluginServices services, CollisionContext contact)
    {
        foreach (var rule in Rules)
        {
            if (rule.Matches(contact.First, contact.Second)) return rule.Prepare(services, contact);
            if (rule.Matches(contact.Second, contact.First)) return rule.Prepare(services, contact.Reverse());
        }
        return null;
    }
}

internal sealed record CompiledEffect(CollisionRecipients Recipients, CollisionEffect Prepare);

internal sealed record CompiledRule(string First, string Second, CollisionCondition Condition, CompiledEffect[] Effects)
{
    public bool Matches(IGameItem first, IGameItem second) =>
        Equals(BattleItemProperties.Read(first, SerializationDependencies.KindProperty), First) &&
        Equals(BattleItemProperties.Read(second, SerializationDependencies.KindProperty), Second) &&
        Condition.Matches(first, second);

    public ICommand Prepare(IGamePluginServices services, CollisionContext contact) =>
        new MacroCommand(Effects.SelectMany(effect => effect.Recipients(contact)
            .Select(recipient => effect.Prepare(services, recipient))).ToArray());
}
