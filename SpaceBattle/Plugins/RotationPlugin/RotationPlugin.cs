using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class RotationPlugin : IGamePlugin
{
    public void Configure(IGamePluginRegistration registration)
        => Register(registration, registration, registration);

    private static void Register(IPluginItemRegistration items, IPluginCodeGenerationRegistration code,
        IPluginRuleRegistration actions)
    {
        items.RegisterItemProperties("Ship", "Direction?", "AngularVelocity?");
        items.RegisterItemProperties("Tanker", "Direction?", "AngularVelocity?");
        code.RegisterGeneratedCommands(typeof(RotateCommand));
        var key = GeneratedNames.CommandDependency(typeof(RotateCommand));
        actions.RegisterAction(new GamePluginAction("Rotation", [key], [key]));
    }
}
