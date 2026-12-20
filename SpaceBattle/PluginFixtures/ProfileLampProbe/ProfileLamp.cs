using System.Text.Json.Nodes;
using Platform.Contracts;
using SpaceBattle.Contracts;
using SpaceBattle.Modules;

namespace SpaceBattle.PluginFixtures;

public sealed class LampModule : IApplicationModule
{
    public string Id => "lamp.profile";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration) =>
        registration.Provide<IGamePluginSource, GameModuleSource<ProfileLamp>>(Lifetime.Process, multiple: true);
}

internal sealed class ProfileLamp : IGameModule
{
    public ProfileLamp() { }

    public void Configure(IGameModuleBuilder builder)
    {
        builder.OwnedItem("Lamp", "switch", players => players.Single());
        var state = builder.State("Lamp.State", () => new LampState());
        state.Command("Toggle", (lamp, _, input) =>
        {
            if (input.GetProperty("id").GetString() != "switch") throw new ArgumentException("Unknown switch.");
            lamp.Lit = !lamp.Lit;
        });
        state.Project((lamp, _) => new JsonObject { ["lit"] = lamp.Lit });
        state.Snapshot("lamp", lamp => new JsonObject { ["lit"] = lamp.Lit },
            (lamp, saved) => lamp.Lit = saved["lit"]!.GetValue<bool>());
    }

    private sealed class LampState
    {
        public bool Lit { get; set; }
    }
}
