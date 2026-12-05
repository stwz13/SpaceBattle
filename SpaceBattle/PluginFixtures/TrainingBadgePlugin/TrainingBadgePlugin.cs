using SpaceBattle.Lib;

namespace SpaceBattle.PluginFixtures;

[DependsOn("training-v1")]
public sealed class TrainingBadgePlugin : IGamePlugin
{
    private static readonly GamePluginMacro MarkShip = new("Plugins.Training.MarkShip", typeof(IGameItem));

    public void Configure(IGamePluginRegistration registration) =>
        registration.RegisterMacroStep(MarkShip, "Plugins.TrainingBadge.SetBadge", (_, args) =>
            new CallbackCommand(() =>
            {
                var item = (IGameItem)args[0];
                item.SetProperty("TrainingBadge", item.GetProperty("TrainingBeacon"));
            }));
}
