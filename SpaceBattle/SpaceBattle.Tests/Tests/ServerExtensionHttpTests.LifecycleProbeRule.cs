using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class ServerExtensionHttpTests
{
    private sealed class LifecycleProbeRule(Action activate, Action suspend) : IBattleTickRule, IBattleTickRuleLifecycle
    {
        public void Activate() => activate();
        public void Suspend() => suspend();
        public void Prepare(IReadOnlyCollection<IGameItem> items, TimeSpan elapsed) { }
        public void Collide(WorldCollisionFrame frame) { }
        public void Complete(IReadOnlyCollection<IGameItem> items) { }
    }
}
