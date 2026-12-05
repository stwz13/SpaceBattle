using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class SingleStepPathsPlugin : IGamePlugin
{
    private static readonly GamePluginService<WorldMovementSegments> Paths =
        GamePluginService<WorldMovementSegments>.Declare("Plugins.Movement.SingleStepPaths");

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterService(Paths, _ => new WorldMovementSegments());
        registration.RegisterService(MovementDependencies.HasPendingPath, services =>
            services.Resolve<WorldMovementSegments>(Paths.Key).HasPath);
        registration.RegisterCommand(MovementDependencies.WritePosition, (services, args) =>
        {
            var item = (IGameItem)args[0];
            var paths = services.Resolve<WorldMovementSegments>(Paths.Key);
            return new TrackMovementWriteCommand((ICommand)args[2], () => (Vector)item.GetProperty(nameof(IMoving.Position)),
                (Vector)args[1], () => paths.EnsureCanRecord(item), path =>
                    services.Resolve<ICommand>(MovementDependencies.RecordPath, item, path).Execute());
        });
        registration.RegisterCommand(MovementDependencies.RecordPath, (services, args) => new CallbackCommand(() =>
            services.Resolve<WorldMovementSegments>(Paths.Key).Record((IGameItem)args[0], (MovementSegment)args[1], services.Undo)));
        registration.RegisterCommand(WorldCollisionDependencies.Check, (services, args) => new CallbackCommand(() =>
            services.Resolve<ICommand>(WorldCollisionDependencies.CheckFrame,
                services.Resolve<WorldMovementSegments>(Paths.Key).TakeFrame((IReadOnlyCollection<IGameItem>)args[0])).Execute()));
        registration.RegisterSnapshotSection("movementSegments",
            services => System.Text.Json.JsonSerializer.SerializeToNode(services.Resolve<WorldMovementSegments>(Paths.Key).Pending
                .Select(entry => SavedMovement.From(entry.Item, entry.Segment))),
            (services, data) =>
            {
                var items = services.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage).GetSnapshot()
                    .ToDictionary(item => (string)item.GetProperty(SerializationDependencies.IdProperty), StringComparer.Ordinal);
                var paths = data.Deserialize<SavedMovement[]>()!.Where(path => items.ContainsKey(path.ItemId))
                    .Select(path => (items[path.ItemId], new MovementSegment(new Vector(path.StartX, path.StartY), new Vector(path.EndX, path.EndY))));
                services.Resolve<WorldMovementSegments>(Paths.Key).Restore(paths.ToArray());
            });
    }
}
