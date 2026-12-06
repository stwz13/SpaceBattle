using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class RotationPlugin : IGamePlugin
{
    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterItemProperties("Ship", "Direction?", "AngularVelocity?");
        registration.RegisterItemProperties("Tanker", "Direction?", "AngularVelocity?");
        registration.RegisterGeneratedCommands(typeof(RotateCommand));
        var key = GeneratedNames.CommandDependency(typeof(RotateCommand));
        registration.RegisterAction(new GamePluginAction("Rotation", [key], [key]));
    }
}
