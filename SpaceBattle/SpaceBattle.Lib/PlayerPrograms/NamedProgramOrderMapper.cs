using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

public class NamedProgramOrderMapper(string command) : IProgramOrderMapper
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public ProgramOrderPayload Map(PlayerIdentity player, ProgramOrder order) =>
        new(command, JsonSerializer.SerializeToElement(order, Json));
}
