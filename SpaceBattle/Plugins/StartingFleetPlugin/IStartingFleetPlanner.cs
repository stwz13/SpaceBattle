using System.Text.Json;

namespace SpaceBattle.Lib;

public interface IStartingFleetPlanner
{
    void Validate(JsonElement value);
    void ValidateRoster(JsonElement value, IReadOnlyList<string> participants);
    IEnumerable<KeyValuePair<string, IEnumerable<string>>> Schemas(JsonElement value);
    IReadOnlyList<StartingFleetItem> Build(JsonElement value, IReadOnlyList<string> participants, IValueCodec values);
}
