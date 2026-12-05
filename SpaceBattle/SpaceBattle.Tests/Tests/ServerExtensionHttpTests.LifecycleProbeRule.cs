using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class ServerExtensionHttpTests
{
    private sealed class LifecycleProbeRule(Action activate, Action suspend) : IGameMechanicLifecycle
    {
        public void Activate() => activate();
        public void Suspend() => suspend();
    }
}
