using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class StateSectionProbe<T>(string name, Func<T, JsonElement?> read) : IStateSectionProvider<T>
{
    public string Name => name;
    public JsonElement? Read(T source) => read(source);
}
