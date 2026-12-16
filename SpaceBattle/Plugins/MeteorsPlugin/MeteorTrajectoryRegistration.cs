using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

public static class MeteorTrajectoryRegistration
{
    private const string Key = "GamePlugins.MeteorTrajectory";

    public static void Register(Func<IMeteorTrajectory> create)
    {
        ArgumentNullException.ThrowIfNull(create);
        IoCRegistrar.Register(Key, _ => create());
    }

    public static IMeteorTrajectory Resolve(bool roundBased, int width) =>
        ScopeExecution.TryResolve<IMeteorTrajectory>(Key, out var custom) ? custom :
            roundBased ? new RoundMeteorTrajectory() : new ElapsedMeteorTrajectory(width);
}
