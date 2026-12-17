using SpaceBattle.Contracts;

namespace SpaceBattle.PluginFixtures;

public sealed class Lamp : IDataGameModule
{
    public void Configure(IDataGameBuilder builder)
    {
        builder.OwnedItem("Lamp", "switch", players => players.Single());
        var state = builder.State("Lamp.State", () => new LampState { Lit = false });
        state.Command<SwitchInput>("Toggle", (lamp, _, input) =>
        {
            if (input.Id != "switch") throw new ArgumentException("Unknown switch.");
            lamp.Lit = !lamp.Lit;
        });
        state.Project((lamp, _) => new LampState { Lit = lamp.Lit });
        state.Snapshot("lamp", lamp => lamp, (lamp, saved) => lamp.Lit = saved.Lit);
    }
}
