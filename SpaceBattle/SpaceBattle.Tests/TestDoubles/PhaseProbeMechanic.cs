using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class PhaseProbeMechanic(string name, int marker, Action<string> observe,
    Func<int> complete, Action<int>? onRestore = null) : IGamePlugin
{
    public void Configure(IGamePluginRegistration registration)
    {
        var current = marker;
        var key = "Plugins." + name;
        registration.RegisterMacroStep(BattleMechanicDependencies.BeforeMovementMacro, key + ".Before",
            (_, _) => new CallbackCommand(() => observe("prepare")));
        registration.RegisterMacroStep(BattleMechanicDependencies.CollisionFrameMacro, key + ".Collision",
            (_, _) => new CallbackCommand(() => observe("collide")));
        registration.RegisterMacroStep(BattleMechanicDependencies.AfterCollisionsMacro, key + ".After",
            (_, _) => new CallbackCommand(() =>
            {
                current = complete();
                observe("complete");
            }));
        registration.RegisterSnapshotSection(name, _ => new JsonObject { ["Marker"] = current }, (_, data) =>
        {
            current = data["Marker"]!.GetValue<int>();
            onRestore?.Invoke(current);
        });
    }
}
