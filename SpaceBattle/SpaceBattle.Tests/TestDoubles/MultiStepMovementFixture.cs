using System.Reflection;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal static class MultiStepMovementFixture
{
    internal const string Path = "TestPlugins/MultiStepMovementPlugin.dll";

    public static IGamePlugin Load(string path = Path)
    {
        var assembly = Assembly.LoadFrom(System.IO.Path.Combine(AppContext.BaseDirectory, path));
        var mechanic = assembly.GetExportedTypes().Single(type => typeof(IGamePlugin).IsAssignableFrom(type));
        return (IGamePlugin)Activator.CreateInstance(mechanic)!;
    }
}
