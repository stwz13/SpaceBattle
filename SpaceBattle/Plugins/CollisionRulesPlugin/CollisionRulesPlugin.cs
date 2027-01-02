using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class CollisionRulesPlugin : IGamePlugin
{
    public void Configure(IGamePluginRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        registration.RequireGameStart();
        registration.RequireDependency(CollisionDependencies.FrameDetector);
        registration.RegisterRuleParameter(new GamePluginRule(CollisionRules.Parameter,
            JsonSerializer.SerializeToElement(Array.Empty<object>()), value => CollisionProgram.Read(value))
        {
            ValidateComposition = (value, components) => CollisionProgram.Compile(value, components)
        });
        registration.RegisterService(CollisionRules.Profile, services => CollisionProgram.Compile(
            services.Resolve<JsonElement>(GamePluginRule.SettingsKey(CollisionRules.Parameter)),
            services.Resolve<IGameRuleComponent[]>(GamePluginRule.ComponentsKey)));
    }
}
