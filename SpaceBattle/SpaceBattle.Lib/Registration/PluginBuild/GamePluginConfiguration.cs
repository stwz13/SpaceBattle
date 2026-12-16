namespace SpaceBattle.Lib;

internal sealed record GamePluginConfiguration(GameScope Scope, GamePluginPackage[] Packages, GameRulePlan? Plan,
        IReadOnlyDictionary<string, GamePluginSnapshotSection> Sections, GamePluginPackage.GamePluginTick? Tick,
        IReadOnlyList<Func<IGamePluginServices, IGameMechanicLifecycle>> Lifecycles);
