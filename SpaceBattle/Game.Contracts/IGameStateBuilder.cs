using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceBattle.Contracts;

public interface IGameStateBuilder<T> where T : class
{
    void Command(string name, Action<T, string, JsonElement> execute);
    void Project(Func<T, string, JsonObject> read);
    void Snapshot(string section, Func<T, JsonNode> save, Action<T, JsonNode> restore);
}
