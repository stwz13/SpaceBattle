using SpaceBattle.Lib;

namespace SpaceBattle.Modules;

/// <summary>Creates independent game declarations during profile preparation.
/// Returned plugins must remain usable after the preparation profile has been disposed.</summary>
public interface IGamePluginSource
{
    IEnumerable<IGamePlugin> Create();
}
