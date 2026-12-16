using System.Text.Json;

namespace SpaceBattle.Lib;

public interface IFleetPrototypeFactory
{
    IDictionary<string, object> Instantiate(string kind, IReadOnlyDictionary<string, JsonElement> properties, IValueCodec codec);
}
