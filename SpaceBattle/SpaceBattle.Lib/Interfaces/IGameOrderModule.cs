namespace SpaceBattle.Lib;

/// <summary>Install server defaults once, then bind orders in each candidate game scope.</summary>
public interface IGameOrderModule : ICommand
{
    void Bind(IReadOnlyList<GamePluginPackage> packages, IReadOnlyList<string> participants,
        IReadOnlySet<string> availableActions);
}
