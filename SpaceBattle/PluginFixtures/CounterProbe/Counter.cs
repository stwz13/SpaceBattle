using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.PluginFixtures;

public sealed class Counter : IGamePlugin
{
    private static readonly GamePluginService<State> Value = GamePluginService<State>.Declare("Plugins.Counter.Value");

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterService(Value, _ => new State());
        registration.RegisterItemKind(new GamePluginItemKind("Counter", ["Owner"], serverManaged: true));
        registration.RegisterInitialization(s =>
        {
            var owner = s.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants).Single();
            s.Resolve<IItemCreator>(ItemDependencies.Creator).Create("Counter", "total", [new("Owner", owner)]);
        });
        registration.RegisterCommand(MessageDependencies.CommandKey("Increment"), (services, args) =>
        {
            if (args is not [IAuthenticatedMessage player] ||
                services.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants).Single() != player.PlayerId)
                throw new UnauthorizedAccessException();
            return new CallbackCommand(() =>
            {
                checked { services.Resolve<State>(Value.Key).Count++; }
            });
        });
        registration.RegisterService(GameProjections.State, s => _ =>
            new JsonObject { ["count"] = s.Resolve<State>(Value.Key).Count });
        registration.RegisterSnapshotSection("counter", s => JsonValue.Create(s.Resolve<State>(Value.Key).Count),
            (s, node) => s.Resolve<State>(Value.Key).Count = node.GetValue<int>());
    }

    private sealed class State
    {
        public int Count { get; set; }
    }
}
