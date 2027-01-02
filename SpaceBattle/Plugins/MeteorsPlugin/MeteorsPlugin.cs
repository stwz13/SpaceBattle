using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

public sealed class MeteorsPlugin : IVersionedGamePlugin
{
    public PluginProfile Profile { get; } = new(Rules: 2)
    {
        Sections = [new PluginSectionSchema("Battle.Meteors", 2, true, MeteorFieldSnapshot.Valid)]
    };

    private const string Parameter = "Battle.Meteors";
    private static readonly GamePluginService<MeteorField> Field = GamePluginService<MeteorField>.Declare("Plugins.Meteors.Field");
    private static readonly GamePluginService<IMeteorSchedule> Schedule =
        GamePluginService<IMeteorSchedule>.Declare("Plugins.Meteors.Schedule");
    private static readonly string PositionSetter =
        GeneratedNames.PropertyDependency(typeof(IMoving), typeof(IMoving).GetProperty(nameof(IMoving.Position))!) + ".Set";

    private static readonly GamePluginService<IGameObjectIds> Ids =
        GamePluginService<IGameObjectIds>.Declare("Plugins.Meteor.Ids");

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterIds(Ids, 2);
        ArgumentNullException.ThrowIfNull(registration);
        var options = registration.ServerSettings.ValueKind == JsonValueKind.Undefined
            ? new MeteorFieldOptions { LeftX = -30, RightX = 50, MinY = -4, MaxY = 4, MaxActive = 32 }
            : registration.ServerSettings.Deserialize<MeteorFieldOptions>() ?? throw new ArgumentException("Expected field options.");
        var region = options.Read();
        var defaults = JsonSerializer.SerializeToElement(new { intervalRounds = 2, speed = 2, maxActive = Math.Min(2, region.MaxActive) });
        registration.RequireDependency(BattleRoundDependencies.Rounds);
        registration.RegisterItemKind(new GamePluginItemKind(Meteor.Kind, Meteor.Properties, serverManaged: true));
        registration.RegisterRuleParameter(new GamePluginRule(Parameter, defaults, value => MeteorRule.Read(value, region)));
        registration.RegisterService(Field, services => Create(services, region));
        registration.RegisterService(Schedule, services =>
        {
            var rounds = services.Resolve<IBattleRounds>(BattleRoundDependencies.Rounds.Key);
            var settings = MeteorRule.Read(services.Resolve<JsonElement>(GamePluginRule.SettingsKey(Parameter)), region);
            return new RoundMeteorSchedule(rounds, settings.IntervalRounds);
        });
        registration.RegisterLifecycle(services => new FieldActivation(() => services.Resolve<MeteorField>(Field.Key)));
        registration.RegisterMacroStep(BattleMechanicDependencies.BeforeMovementMacro, "Plugins.Meteors.Move",
            (services, args) => new CallbackCommand(() => services.Resolve<MeteorField>(Field.Key).Prepare(
                (IReadOnlyCollection<IGameItem>)args[0])));
        registration.RequireDependency(BattleServices.Ships);
        registration.RequireDependency(CollisionDependencies.FrameDetector);
        registration.RegisterMacroStep(BattleMechanicDependencies.AfterCollisionsMacro, "Plugins.Meteors.Retire",
            (services, args) => new CallbackCommand(() =>
                services.Resolve<MeteorField>(Field.Key).Complete((IReadOnlyCollection<IGameItem>)args[0])));
        registration.RegisterSnapshotSection(Parameter,
            services => JsonSerializer.SerializeToNode(services.Resolve<MeteorField>(Field.Key).Save()),
            (services, data) => services.Resolve<MeteorField>(Field.Key).Restore(data.Deserialize<MeteorFieldSnapshot>()!));
    }

    public sealed record MeteorParticipant() : CollisionParticipant(Meteor.Kind, services => new ContactPolicy(
            Meteor.IsMeteor, Meteor.IsActive, (_, _) => true,
            services.Resolve<IBattleShipClassifier>(BattleServices.Ships.Key).IsShip,
            (_, target) => CollisionRules.Destroy(services, target),
            services.Resolve<MeteorField>(Field.Key).Retire));

    private static MeteorField Create(IGamePluginServices services, MeteorRegion region)
    {
        var settings = MeteorRule.Read(services.Resolve<JsonElement>(GamePluginRule.SettingsKey(Parameter)), region);
        var policy = new MeteorSpawnPolicy(settings.Speed, settings.MaxActive, region);
        var objects = new MeteorObjects(policy, services.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage),
            (id, properties) => services.Resolve<IGameItem>(ItemDependencies.Create, Meteor.Kind, id, properties),
            services.Resolve<IGameObjectIds>(Ids.Key).Next);
        var motion = new MeteorMotion(region,
            (item, position) => services.Resolve<ICommand>(PositionSetter, item, position).Execute())
        {
            Trajectory = MeteorTrajectoryRegistration.Resolve()
        };
        return new MeteorField(policy, objects, motion, services.Resolve<IMeteorSchedule>(Schedule.Key));
    }

    private sealed class FieldActivation(Func<MeteorField> field) : IGameMechanicLifecycle
    {
        public void Activate() => field().Activate();
        public void Suspend() { }
    }
}
