using System.Text.Json.Nodes;
using SpaceBattle.Contracts;

namespace SpaceBattle.PluginFixtures;

public sealed class Counter : IGameModule
{
    public void Configure(IGameModuleBuilder builder)
    {
        builder.OwnedItem("Counter", "total", players => players.Single());
        var value = builder.State("Counter.Value", () => new State());
        value.Command("Increment", (state, _, _) => state.Count = checked(state.Count + 1));
        value.Project((state, _) => new JsonObject { ["count"] = state.Count });
        value.Snapshot("counter", state => JsonValue.Create(state.Count),
            (state, data) => state.Count = data.GetValue<int>());
    }

    private sealed class State
    {
        public int Count { get; set; }
    }
}
