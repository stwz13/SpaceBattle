using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.PluginFixtures;

public sealed class TeleportMotionPlugin : IGamePlugin
{
    private static readonly GamePluginService<HashSet<string>> Arrivals =
        GamePluginService<HashSet<string>>.Declare("Plugins.Teleport.Arrivals");

    public void Configure(IGamePluginRegistration registration)
    {
        registration.ActivateAfterTick();
        registration.RegisterService(Arrivals, _ => new HashSet<string>(StringComparer.Ordinal));
        registration.RegisterService(MovementDependencies.HasPendingPath, services => item =>
            services.Resolve<HashSet<string>>(Arrivals.Key).Contains(ItemId(item)));
        registration.RegisterCommand(MovementDependencies.WritePosition, (services, args) =>
        {
            var item = (IGameItem)args[0];
            var write = (ICommand)args[2];
            return new CallbackCommand(() =>
            {
                write.Execute();
                var arrivals = services.Resolve<HashSet<string>>(Arrivals.Key);
                var id = ItemId(item);
                if (arrivals.Add(id))
                    services.Undo?.Record(() => arrivals.Remove(id));
            });
        });
        registration.RegisterCommand(WorldCollisionDependencies.Check, (services, args) =>
        {
            var items = (IReadOnlyCollection<IGameItem>)args[0];
            return new CallbackCommand(() =>
            {
                var arrivals = services.Resolve<HashSet<string>>(Arrivals.Key);
                foreach (var item in items.Where(item => arrivals.Contains(ItemId(item))))
                {
                    var position = item.GetProperty(nameof(IMoving.Position));
                    var contact = items.Any(other => !ReferenceEquals(other, item)
                        && Equals(other.GetProperty(nameof(IMoving.Position)), position));
                    item.SetProperty("TeleportContact", contact);
                }
                arrivals.Clear();
            });
        });
        registration.RegisterSnapshotSection("teleportArrivals",
            services =>
            {
                var arrivals = services.Resolve<HashSet<string>>(Arrivals.Key);
                return arrivals.Count == 0 ? null : JsonSerializer.SerializeToNode(arrivals.ToArray());
            },
            (services, data) => services.Resolve<HashSet<string>>(Arrivals.Key).UnionWith(data.Deserialize<string[]>()!));
    }

    private static string ItemId(IGameItem item) => (string)item.GetProperty(SerializationDependencies.IdProperty);
}
