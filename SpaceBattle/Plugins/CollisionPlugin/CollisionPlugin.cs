using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class CollisionPlugin : IGamePlugin
{

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RequireDependency<ICommand>(WorldCollisionDependencies.Check);
        var catalog = registration.ServerSettings.ValueKind == System.Text.Json.JsonValueKind.Undefined
            ? GeneratedCollisionCatalog.Default : GeneratedCollisionCatalog.Load(registration.ServerSettings);
        registration.RegisterService(CollisionDependencies.PairDetector, _ => catalog);
        registration.RegisterService(BattleServices.Detector, _ => new SegmentProjectileCollisionDetector(catalog));
        registration.RegisterService(CollisionDependencies.FrameDetector, services =>
            new IndexedFrameCollisionDetector(services.Resolve<IProjectileCollisionDetector>(BattleServices.Detector.Key)));
        registration.RegisterMacro(BattleMechanicDependencies.CollisionFrameMacro);
        registration.RegisterMacroStep(BattleMechanicDependencies.CollisionFrameMacro, "Plugins.Collisions.Process",
            (services, args) =>
            {
                ScopeExecution.TryResolve<ICollisionReaction>(CollisionRules.Profile.Key, out var profile);
                var policies = services.Resolve<IGameRuleComponent[]>(GamePluginRule.ComponentsKey)
                    .OfType<CollisionParticipant>().Select(participant => participant.Create(services)).ToArray();
                return new ProcessContacts((WorldCollisionFrame)args[0],
                    services.Resolve<IFrameCollisionDetector>(CollisionDependencies.FrameDetector.Key),
                    services, policies, profile);
            });
        registration.RegisterMacroStep(BattleMechanicDependencies.CollisionsMacro, "Plugins.Collisions.Check", (services, args) =>
            services.Resolve<ICommand>(WorldCollisionDependencies.Check, args));
        registration.RegisterCommand(WorldCollisionDependencies.CheckFrame, (services, args) =>
            services.Resolve<ICommand>(BattleMechanicDependencies.CollisionFrame, args));
    }
}
