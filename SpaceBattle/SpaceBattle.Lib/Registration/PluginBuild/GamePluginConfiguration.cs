namespace SpaceBattle.Lib;

internal sealed record GamePluginConfiguration(GameScope Scope, GamePluginPackage[] Packages, GameRulePlan? Plan,
        IReadOnlyDictionary<string, GamePluginSnapshotSection> Sections, GamePluginPackage.GamePluginTick? Tick,
        IReadOnlyList<Func<IGamePluginServices, IGameMechanicLifecycle>> Lifecycles)
{
    public IReadOnlyList<string> TickListeners { get; } = Packages.SelectMany(package => package.Services)
        .Where(pair => typeof(ICommittedTickListener).IsAssignableFrom(pair.Value.ProvidedType))
        .Select(pair => pair.Key).ToArray();
}
