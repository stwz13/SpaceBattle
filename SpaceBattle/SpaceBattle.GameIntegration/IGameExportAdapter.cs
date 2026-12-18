using SpaceBattle.Lib;

namespace SpaceBattle.Modules;

public interface IGameExportAdapter
{
    int Priority { get; }
    bool Supports(Type type);
    IGamePlugin Create(Type type);
}
