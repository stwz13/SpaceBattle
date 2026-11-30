using System.Text.Json;

namespace SpaceBattle.Lib;

/// <summary>Adds an optional named JSON section to the supplied, authorized view.</summary>
public interface IStateSectionProvider<in T>
{
    string Name { get; }
    JsonElement? Read(T source);
}
