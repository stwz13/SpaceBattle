using SpaceBattle.Contracts;
using System.Text.Json.Nodes;

namespace SpaceBattle.Modules;

internal sealed class JsonStatePort<T>(IGameStateBuilder<T> target) : IEncodedState<T> where T : class
{
    public void Command(string name, Action<T, string, string> execute) =>
        target.Command(name, (state, player, input) => execute(state, player, input.GetRawText()));

    public void Project(Func<T, string, string> read) =>
        target.Project((state, player) => JsonNode.Parse(read(state, player))!.AsObject());

    public void Snapshot(string section, Func<T, string> save, Action<T, string> restore) =>
        target.Snapshot(section, state => JsonNode.Parse(save(state))!,
            (state, input) => restore(state, input.ToJsonString()));
}
