using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class CollisionProbeBattleModule(TaskCompletionSource<WorldCollisionFrame> observed) : IBattleModule
{
    public BattleModuleHooks Install(BattleModuleContext context)
    {
        if (!context.Parameters["Probe.Enabled"].GetBoolean()) return new BattleModuleHooks();

        return new BattleModuleHooks
        {
            Collisions = frame => new CallbackCommand(() => observed.TrySetResult(frame))
        };
    }
}
