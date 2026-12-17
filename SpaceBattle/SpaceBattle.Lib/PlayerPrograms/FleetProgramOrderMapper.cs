using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

public sealed class FleetProgramOrderMapper : IProgramOrderMapper
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public ProgramOrderPayload Map(PlayerIdentity player, ProgramOrder order) =>
        new(FleetOrderCommand.Name, JsonSerializer.SerializeToElement(order, Json));
}
