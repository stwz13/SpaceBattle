using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public interface IVersionedGamePlugin : IGamePlugin
{
    PluginProfile Profile { get; }
}
