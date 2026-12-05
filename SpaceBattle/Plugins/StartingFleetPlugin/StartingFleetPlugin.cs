using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class StartingFleetPlugin : IGamePlugin
{
    private const string Parameter = "Fleet.Starting";

    public void Configure(IGamePluginRegistration registration)
    {
        using var stream = typeof(StartingFleetPlugin).Assembly.GetManifestResourceStream("StartingFleets.json")!;
        using var reader = new StreamReader(stream);
        var planner = new StartingFleetPlanner(StartingFleetCatalog.Parse(reader.ReadToEnd(), ["Ship", "Tanker"], []));
        registration.RegisterRuleParameter(new GamePluginRule(Parameter, JsonSerializer.SerializeToElement<object?>(null), value =>
        {
            if (value.ValueKind != JsonValueKind.Null) planner.Validate(value);
        }));
        registration.RegisterInitialization(services =>
        {
            var selection = services.Resolve<JsonElement>(GamePluginRule.SettingsKey(Parameter));
            if (selection.ValueKind == JsonValueKind.Null) return;
            var participants = services.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants);
            var items = planner.Build(selection, participants, services.Resolve<IValueCodec>(SerializationDependencies.Codec));
            new CreateStartingFleetsCommand(services.Resolve<IItemCreator>(ItemDependencies.Creator), items).Execute();
        });
    }
}
