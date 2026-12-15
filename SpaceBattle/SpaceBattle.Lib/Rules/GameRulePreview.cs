using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed record GameRulePreview(
    long Revision,
    IReadOnlyList<string> Plugins,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Actions,
    IReadOnlyDictionary<string, JsonElement> Parameters,
    IReadOnlyList<string> DeclaredParameters,
    IReadOnlyList<string> DefaultedParameters,
    IReadOnlyList<string> ItemKinds);
