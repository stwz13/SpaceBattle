using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

/// <summary>Stateless automatic source. Must support concurrent calls and cancellation across games.</summary>
public interface IRegisteredOrderSource : IOrderSource
{
    string Name { get; }
}
