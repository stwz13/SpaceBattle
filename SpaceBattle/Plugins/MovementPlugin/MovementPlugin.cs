using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class MovementPlugin : IGamePlugin
{
    private const string Velocity = "Plugins.Movement.Velocity";
    private static readonly GamePluginService<WorldMovement> Movement =
        GamePluginService<WorldMovement>.Declare("Plugins.Movement.State");

    public void Configure(IGamePluginRegistration registration)
    {
        var settings = registration.ServerSettings;
        var consumeFuel = settings.ValueKind == JsonValueKind.Undefined ||
            !settings.TryGetProperty("consumeFuel", out var value) || value.GetBoolean();
        Type[] commands = consumeFuel
            ? [typeof(CheckFuelCommand), typeof(MoveCommand), typeof(BurnFuelCommand)]
            : [typeof(MoveCommand)];
        registration.RegisterItemProperties("Ship", "Position", "Direction", "Speed", consumeFuel ? "Fuel" : "Fuel?", "FuelConsumption?");
        registration.RegisterItemProperties("Tanker", "Position?", "Direction?", "Speed?", "Fuel?", "FuelConsumption?");
        registration.RegisterGeneratedCommands(commands);
        registration.RegisterGeneratedAdapters([], [new Dependency(typeof(IMoving), nameof(IMoving.Velocity), Velocity)]);
        var speed = new ShipSpeedRule();
        registration.RegisterRuleParameter(new GamePluginRule(speed.Name, speed.Validate));
        IGameParameterReader<int> reader = speed;
        registration.RegisterDependency(Velocity, (services, args) =>
        {
            var item = (IGameItem)args[0];
            if (BattleItemProperties.Read<Vector>(item, nameof(IMoving.Velocity)) is { } stored) return stored;
            var configured = services.Resolve<JsonElement>(GamePluginRule.SettingsKey(speed.Name));
            var amount = configured.ValueKind != JsonValueKind.Undefined
                && BattleItemProperties.Read<string>(item, SerializationDependencies.KindProperty) == "Ship"
                ? reader.ReadValue(configured) : (int)item.GetProperty("Speed");
            return VelocityCalculation.FromSpeedAndDirection(amount, (Angle)item.GetProperty("Direction"));
        });
        registration.RegisterService(Movement, services => new WorldMovement([], (action, item) =>
            services.Resolve<ICommand>("Commands.Action", action, item), run =>
                services.Resolve<IErrorRecovery>(ErrorDependencies.Recovery, services.Resolve<string>(GamePluginDependencies.GameId)).Execute(run)));
        registration.RequireDependency(MovementDependencies.HasPendingPath);
        registration.RequireDependency<ICommand>(MovementDependencies.WritePosition);
        registration.RegisterPropertyWriter<IMoving>(nameof(IMoving.Position), (services, item, value, write) =>
            services.Resolve<ICommand>(MovementDependencies.WritePosition, item, value, write));
        RegisterToggle(registration, registration, "StartMovement", MovementDependencies.Start, true);
        RegisterToggle(registration, registration, "StopMovement", MovementDependencies.Stop, false);

        var steps = commands.Select(GeneratedNames.CommandDependency).ToArray();
        registration.RegisterAction(new GamePluginAction("Movement", steps, steps, fixedSequence: true));
        registration.RegisterMacroStep(BattleMechanicDependencies.MovementMacro, MovementDependencies.Advance, (services, args) =>
            new CallbackCommand(() => services.Resolve<WorldMovement>(Movement.Key).Advance((IReadOnlyCollection<IGameItem>)args[0],
                services.Resolve<Func<IGameItem, bool>>(MovementDependencies.HasPendingPath.Key))));
        registration.RegisterSnapshotSection("activeMovement",
            services => JsonSerializer.SerializeToNode(Storage(services).GetSnapshot()
                .Where(services.Resolve<WorldMovement>(Movement.Key).IsActive).Select(item => (string)item.GetProperty(SerializationDependencies.IdProperty))),
            (services, data) =>
            {
                var active = data.Deserialize<string[]>()!.ToHashSet(StringComparer.Ordinal);
                var movement = services.Resolve<WorldMovement>(Movement.Key);
                foreach (var item in Storage(services).GetSnapshot().Where(item => active.Contains((string)item.GetProperty(SerializationDependencies.IdProperty))))
                    movement.Start(item);
            });
    }

    private static IGameItemStorage Storage(IGamePluginServices services) =>
        services.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage);

    private static void RegisterToggle(IPluginCommandRegistration commands, IPluginRuleRegistration rules,
        string name, string key, bool active)
    {
        commands.RegisterCommand(key, (services, args) => new CallbackCommand(() =>
            services.Resolve<WorldMovement>(Movement.Key).SetActive((IGameItem)args[0], active, services.Undo)));
        rules.RegisterAction(new GamePluginAction(name, [key], [key], fixedSequence: true));
    }
}
