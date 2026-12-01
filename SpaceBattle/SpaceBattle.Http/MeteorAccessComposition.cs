using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class MeteorAccessComposition
{
    public static void Configure(ServerOptions options)
    {
        var command = ItemDependencies.CreateCommandKey;
        if (!options.CommandTargets.ContainsKey(command)) return;
        options.CommandAccessRules = new Dictionary<string, string[]>(options.CommandAccessRules)
        {
            [command] = (options.CommandAccessRules.GetValueOrDefault(command) ?? ["new-owner"])
                .Append(RegisterIoCDependencyMeteors.AccessRule).Distinct(StringComparer.Ordinal).ToArray()
        };
    }
}
