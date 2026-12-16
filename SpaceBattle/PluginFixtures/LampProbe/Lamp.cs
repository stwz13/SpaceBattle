using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.PluginFixtures;

public sealed class Lamp : IGamePlugin
{
    private static readonly GamePluginService<JsonObject> State = GamePluginService<JsonObject>.Declare("Plugins.Lamp.State");

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterItemKind(new GamePluginItemKind("Lamp", ["Owner"], serverManaged: true));
        registration.RegisterInitialization(s => s.Resolve<IItemCreator>(ItemDependencies.Creator)
            .Create("Lamp", "switch", [new("Owner", s.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants).Single())]));
        registration.RegisterService(State, _ => new JsonObject { ["lit"] = false });
        registration.RegisterCommand(MessageDependencies.CommandKey("Toggle"), (services, _) => new CallbackCommand(() =>
        {
            var state = services.Resolve<JsonObject>(State.Key);
            state["lit"] = !state["lit"]!.GetValue<bool>();
        }));
        registration.RegisterService(GameProjections.State, s => _ => s.Resolve<JsonObject>(State.Key).DeepClone().AsObject());
        registration.RegisterSnapshotSection("lamp", s => s.Resolve<JsonObject>(State.Key).DeepClone(),
            (s, node) => s.Resolve<JsonObject>(State.Key)["lit"] = node["lit"]!.GetValue<bool>());
    }
}
