using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Contracts;
using SpaceBattle.Lib;

namespace SpaceBattle.Modules;

internal sealed class GameStateBuilder<T>(IPluginCommandRegistration commands, IPluginServiceRegistration services,
    IPluginSnapshotRegistration snapshots, GamePluginService<T> key)
    : IGameStateBuilder<T> where T : class
{
    private T State(IGamePluginServices services) => services.Resolve<T>(key.Key);

    public void Command(string name, Action<T, string, JsonElement> execute)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(execute);
        commands.RegisterCommand(MessageDependencies.CommandKey(name), (services, args) =>
        {
            if (args is not [IAuthenticatedMessage message] ||
                !services.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants).Contains(message.PlayerId, StringComparer.Ordinal))
                throw new UnauthorizedAccessException();
            return new CallbackCommand(() => execute(State(services), message.PlayerId, message.Args));
        });
    }

    public void Project(Func<T, string, JsonObject> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        services.RegisterService(GameProjections.State, services => player => read(State(services), player.PlayerId));
    }

    public void Snapshot(string section, Func<T, JsonNode> save, Action<T, JsonNode> restore)
    {
        ArgumentNullException.ThrowIfNull(save);
        ArgumentNullException.ThrowIfNull(restore);
        snapshots.RegisterSnapshotSection(section, services => save(State(services)),
            (services, node) => restore(State(services), node));
    }
}
