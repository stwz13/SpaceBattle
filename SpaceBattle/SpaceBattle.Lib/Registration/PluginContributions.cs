namespace SpaceBattle.Lib;

public static class PluginContributions
{
    internal const string ProviderKeys = "GamePlugins.ProviderKeys";

    /// <summary>Exact declared contract, in composition order, with the original service lifetime.</summary>
    public static IEnumerable<T> ResolveAll<T>(this IGamePluginServices services) where T : class =>
        services.Resolve<IEnumerable<string>>(ProviderKeys, typeof(T)).Select(key => services.Resolve<T>(key));
}
