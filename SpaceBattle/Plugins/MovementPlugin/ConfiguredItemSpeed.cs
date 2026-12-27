using System.Text.Json;

namespace SpaceBattle.Lib;

internal sealed class ConfiguredItemSpeed(string kind, JsonElement settings, IGameParameterReader<int> reader) : IItemSpeed
{
    public int? Read(IGameItem item) => settings.ValueKind != JsonValueKind.Undefined &&
        BattleItemProperties.Read<string>(item, SerializationDependencies.KindProperty) == kind
        ? reader.ReadValue(settings) : null;
}
