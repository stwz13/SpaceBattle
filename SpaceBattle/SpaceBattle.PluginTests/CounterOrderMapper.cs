using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.PluginTests;

internal sealed class CounterOrderMapper : IProgramOrderMapper
{
    public ProgramOrderPayload Map(PlayerIdentity player, ProgramOrder order) =>
        order.Action == "Count"
            ? new("Increment", JsonSerializer.SerializeToElement(new { id = order.Id }))
            : throw new ArgumentException("Unsupported counter action.");
}
