using SpaceBattle.Lib;

namespace SpaceBattle.Examples;

public sealed class TrainingGamePlugin : IGamePlugin
{
    private static readonly GamePluginMacro MarkShip = new("Plugins.Training.MarkShip", typeof(IGameItem));

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterMacro(MarkShip);
        registration.RegisterMacroStep(MarkShip, "Plugins.Training.SetBeacon", (_, args) =>
            new CallbackCommand(() => ((IGameItem)args[0]).SetProperty("TrainingBeacon", true)));
        registration.RegisterMacroStep(BattleMechanicDependencies.AfterCollisionsMacro, "Plugins.Training.MarkShips",
            (services, args) => new CallbackCommand(() =>
            {
                var items = (IReadOnlyCollection<IGameItem>)args[0];
                foreach (var item in items.Where(item => Equals(item.GetProperty("Kind"), "Ship")))
                    services.Resolve<ICommand>(MarkShip.Key, item).Execute();
            }));
    }
}
