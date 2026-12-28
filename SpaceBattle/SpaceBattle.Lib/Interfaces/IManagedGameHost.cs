namespace SpaceBattle.Lib;

public partial interface IManagedGameHost : IGameHost
{
    string Id { get; }
    ICommandTarget Thread { get; }
    GameHostState State { get; }
    IManagedGame Game { get; }
    IGameRunner Runner { get; }
    /// <summary>Lifecycle of the current game. Hosts without lifecycle hooks use an inert implementation.</summary>
    IGameActivation Activation => GameActivation.None;
    Task Execute(Action action);
    Task Enqueue(Action action);
    Task Wake();
    Task<string> PauseAndSnapshot();
    Task Resume();
    void MarkStopped();
}
