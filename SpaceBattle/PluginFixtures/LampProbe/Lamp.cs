using System.Text.Json.Nodes;
using SpaceBattle.Contracts;

namespace SpaceBattle.PluginFixtures;

public sealed class Lamp : IGameModule
{
    public void Configure(IGameModuleBuilder builder)
    {
        builder.OwnedItem("Lamp", "switch", players => players.Single());
        var state = builder.State("Lamp.State", () => new JsonObject { ["lit"] = false });
        state.Command("Toggle", (lamp, _, _) => lamp["lit"] = !lamp["lit"]!.GetValue<bool>());
        state.Project((lamp, _) => lamp.DeepClone().AsObject());
        state.Snapshot("lamp", lamp => lamp.DeepClone(), (lamp, data) => lamp["lit"] = data["lit"]!.GetValue<bool>());
    }
}
