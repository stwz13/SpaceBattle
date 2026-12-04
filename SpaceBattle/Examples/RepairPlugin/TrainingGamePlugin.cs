using SpaceBattle.Lib;

namespace SpaceBattle.Examples;

public sealed class TrainingGamePlugin : IGamePlugin
{
    private const string MarkShips = "Plugins.Training.MarkShips";

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterCommand(GeneratedNames.CommandDependency(typeof(RotateCommand)), (services, args) =>
        {
            var rotating = services.Resolve<IRotating>(GeneratedNames.AdapterDependency(typeof(IRotating)), args);
            return new CallbackCommand(() => rotating.Direction += rotating.AngularVelocity + new Angle(1));
        });
        registration.RegisterCommand(MarkShips, (_, args) => args is [IReadOnlyCollection<IGameItem> items]
            ? new CallbackCommand(() => Mark(items))
            : throw new ArgumentException("Expected the items for this tick."));
        registration.SetTickPhases(WorldCollisionDependencies.Before, MovementDependencies.Advance,
            MarkShips, WorldCollisionDependencies.Check, WorldCollisionDependencies.After);
    }

    private static void Mark(IEnumerable<IGameItem> items)
    {
        foreach (var item in items.Where(item => Equals(item.GetProperty("Kind"), "Ship")))
            item.SetProperty("TrainingBeacon", true);
    }
}
