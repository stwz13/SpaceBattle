using System.Text.Json.Nodes;
using SpaceBattle.Contracts;

namespace SpaceBattle.PluginFixtures;

public sealed class Score : IGameModule
{
    public void Configure(IGameModuleBuilder builder)
    {
        builder.OwnedItem("Scorecard", "scorecard", players => players.Single());
        var scores = builder.State("HighScore", () => new JsonObject { ["best"] = 0 });
        scores.Command("Record", (state, _, args) =>
            state["best"] = Math.Max(state["best"]!.GetValue<int>(), args.GetProperty("points").GetInt32()));
        scores.Project((state, _) => state.DeepClone().AsObject());
        scores.Snapshot("score", state => state.DeepClone(),
            (state, data) => state["best"] = data["best"]!.GetValue<int>());
    }
}
