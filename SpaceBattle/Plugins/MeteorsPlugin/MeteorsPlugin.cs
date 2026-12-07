using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

public sealed class MeteorsPlugin : IGamePlugin
{
    private const string Parameter = MeteorRule.Parameter;
    private static readonly GamePluginService<MeteorField> Field = GamePluginService<MeteorField>.Declare("Plugins.Meteors.Field");
    private static readonly GamePluginService<Func<TimeSpan>> Clock = GamePluginService<Func<TimeSpan>>.Declare("Plugins.Meteors.Clock");
    private static readonly string PositionSetter =
        GeneratedNames.PropertyDependency(typeof(IMoving), typeof(IMoving).GetProperty(nameof(IMoving.Position))!) + ".Set";

    public void Configure(IGamePluginRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        var options = registration.ServerSettings.ValueKind == JsonValueKind.Undefined
            ? new MeteorFieldOptions { LeftX = -30, RightX = 50, MinY = -4, MaxY = 4, MaxActive = 32 }
            : registration.ServerSettings.Deserialize<MeteorFieldOptions>() ?? throw new ArgumentException("Expected field options.");
        var region = options.Read();
        var defaults = JsonSerializer.SerializeToElement(new { intervalSeconds = 2, speed = 2, maxActive = Math.Min(2, region.MaxActive) });
        registration.RequireDependency(BattleRoundDependencies.Rounds.Key);
        registration.RegisterItemKind(new GamePluginItemKind(Meteor.Kind, Meteor.Properties, serverManaged: true));
        registration.RegisterRuleParameter(new GamePluginRule(Parameter, MeteorRule.Schema(region), defaults, value => MeteorRule.Read(value)));
        registration.RegisterService(Field, services => Create(services, region));
        registration.RegisterService(Clock, services =>
        {
            var rounds = services.Resolve<IBattleRounds>(BattleRoundDependencies.Rounds.Key);
            var settings = MeteorRule.Read(services.Resolve<JsonElement>(GamePluginRule.SettingsKey(Parameter)));
            // Reuse the serialized timeline, where one unit represents one completed game step.
            if (UsesRounds(rounds, settings)) return () => TimeSpan.FromSeconds(rounds.Number);
            var clock = services.Resolve<IBattleElapsed>(BattleMechanicDependencies.Clock.Key);
            return () => clock.Elapsed;
        });
        registration.RegisterLifecycle(services => new FieldActivation(() => services.Resolve<MeteorField>(Field.Key)));
        registration.RegisterMacroStep(BattleMechanicDependencies.BeforeMovementMacro, "Plugins.Meteors.Move",
            (services, args) => new CallbackCommand(() => services.Resolve<MeteorField>(Field.Key).Prepare(
                (IReadOnlyCollection<IGameItem>)args[0], Elapsed(services))));
        registration.RegisterMacroStep(BattleMechanicDependencies.CollisionFrameMacro, "Plugins.Meteors.Collide",
            (services, args) => new CallbackCommand(() => services.Resolve<MeteorField>(Field.Key).Collide((WorldCollisionFrame)args[0])));
        registration.RegisterMacroStep(BattleMechanicDependencies.AfterCollisionsMacro, "Plugins.Meteors.Retire",
            (services, args) => new CallbackCommand(() =>
                services.Resolve<MeteorField>(Field.Key).Complete((IReadOnlyCollection<IGameItem>)args[0])));
        registration.RegisterSnapshotSection(Parameter,
            services => JsonSerializer.SerializeToNode(services.Resolve<MeteorField>(Field.Key).Save()),
            (services, data) => services.Resolve<MeteorField>(Field.Key).Restore(data.Deserialize<MeteorFieldSnapshot>()!));
    }

    private static TimeSpan Elapsed(IGamePluginServices services) => services.Resolve<Func<TimeSpan>>(Clock.Key)();

    private static bool UsesRounds(IBattleRounds rounds, MeteorRuleSettings settings) =>
        rounds.IsTurnDriven || settings.RoundBased;

    private static MeteorField Create(IGamePluginServices services, MeteorRegion region)
    {
        var settings = MeteorRule.Read(services.Resolve<JsonElement>(GamePluginRule.SettingsKey(Parameter)));
        var roundBased = UsesRounds(services.Resolve<IBattleRounds>(BattleRoundDependencies.Rounds.Key), settings);
        var policy = new MeteorSpawnPolicy(TimeSpan.FromSeconds(settings.IntervalSeconds), settings.Speed, settings.MaxActive, region);
        var objects = new MeteorObjects(policy, services.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage),
            (id, properties) => services.Resolve<IGameItem>(ItemDependencies.Create, Meteor.Kind, id, properties));
        var motion = new MeteorMotion(region,
            (item, position) => services.Resolve<ICommand>(PositionSetter, item, position).Execute(), roundBased);
        return new MeteorField(policy, objects, motion,
            services.Resolve<IBattleShipClassifier>(BattleMechanicDependencies.Ships),
            services.Resolve<IProjectileCollisionDetector>(BattleMechanicDependencies.CollisionDetector), null, Elapsed(services), roundBased);
    }

    private sealed class FieldActivation(Func<MeteorField> field) : IGameMechanicLifecycle
    {
        public void Activate() => field();
        public void Suspend() { }
    }
}
