using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class StartingFleetPlugin(IStartingFleetPlanner planner) : IGamePlugin
{
    private static readonly string Settings = GamePluginRule.SettingsKey(StartingFleetRule.Name);

    private readonly IStartingFleetPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));

    public StartingFleetPlugin() : this(DefaultPlanner()) { }

    private static IStartingFleetPlanner DefaultPlanner()
    {
        using var stream = typeof(StartingFleetPlugin).Assembly.GetManifestResourceStream("StartingFleets.json")!;
        using var reader = new StreamReader(stream);
        return new StartingFleetPlanner(StartingFleetCatalog.Parse(reader.ReadToEnd(), ["Ship", "Tanker"], []));
    }

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterRuleParameter(StartingFleetRule.Create(_planner));
        registration.RegisterService(GamePluginDependencies.ItemCreation, services => _ =>
            services.Resolve<JsonElement>(Settings).ValueKind == JsonValueKind.Null);
        registration.RegisterInitialization(services =>
        {
            var selection = services.Resolve<JsonElement>(Settings);
            if (selection.ValueKind == JsonValueKind.Null) return;
            var participants = services.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants);
            var planner = StartingFleetRule.For(_planner, services.Resolve<GamePluginRuleContext>(GamePluginDependencies.RuleContext));
            var items = planner.Build(selection, participants, services.Resolve<IValueCodec>(SerializationDependencies.Codec));
            new CreateStartingFleetsCommand(services.Resolve<IItemCreator>(ItemDependencies.Creator), items).Execute();
        });
    }
}
