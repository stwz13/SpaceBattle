using System.Reflection;

namespace SpaceBattle.Lib;

internal static class GameValueModules
{
    // Only the trusted application directory, never uploaded player packages.
    public static IReadOnlyList<IGameValueModule> Installed { get; } =
        Directory.EnumerateFiles(AppContext.BaseDirectory, "*.GameValues.dll")
            .Order(StringComparer.Ordinal)
            .SelectMany(path => Assembly.LoadFrom(path).GetExportedTypes())
            .Where(type => type.IsClass && !type.IsAbstract && typeof(IGameValueModule).IsAssignableFrom(type))
            .Select(type => (IGameValueModule)Activator.CreateInstance(type)!).ToArray();
}
