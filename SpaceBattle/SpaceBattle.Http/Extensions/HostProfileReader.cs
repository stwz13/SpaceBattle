namespace SpaceBattle.Http;

internal static class HostProfileReader
{
    public static IEnumerable<(string Name, string Path)> Read(IConfiguration configuration,
        IEnumerable<(string Name, string Path)> defaults)
    {
        var selected = configuration["Server:Profile"];
        if (selected is null) return defaults;
        var profile = configuration.GetSection("Server:Profiles").GetRequiredSection(selected);
        var packages = defaults.ToDictionary(entry => entry.Name, entry => entry.Path, StringComparer.OrdinalIgnoreCase);
        var modules = profile.GetSection("Modules").GetChildren().Select(section =>
        {
            if (section["Path"] is { } path) packages[section.Key] = path;
            return new HostProfile(section.Key, section.GetSection("Requires").Get<string[]>() ?? [],
                section.GetSection("Provides").Get<string[]>() ?? []);
        }).ToArray();
        return HostProfilePlan.Order(modules).Select(name => (name, packages.TryGetValue(name, out var path)
            ? path : throw new FormatException($"Missing host package '{name}'."))).ToArray();
    }
}
