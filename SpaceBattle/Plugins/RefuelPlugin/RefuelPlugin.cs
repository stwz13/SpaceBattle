using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class RefuelPlugin : IGamePlugin
{
    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterItemKind(new GamePluginItemKind("Tanker",
            ["Owner", "FuelReserve", "RefuelAmount"], serverManaged: false) { Roles = ["Battle.Ship"] });
        registration.RegisterItemProperties("Ship", "Fuel?");
        registration.RegisterGeneratedAdapters([typeof(IRefuelTarget), typeof(IRefuelSource)], []);
        const string key = "Context.Refuel";
        registration.RegisterCommand(key, (services, args) =>
        {
            var context = (ICommandContext)args[0];
            return new RefuelCommand(
                services.Resolve<IRefuelTarget>(GeneratedNames.AdapterDependency(typeof(IRefuelTarget)), context.GetItem("Target")),
                services.Resolve<IRefuelSource>(GeneratedNames.AdapterDependency(typeof(IRefuelSource)), context.GetItem("Source")));
        });
        registration.RegisterAction(new GamePluginAction("Refuel", [key], [key], fixedSequence: true)
        {
            ContextOrder = new GameContextOrder("Refuel", "Source", ["Target"])
        });
    }
}
