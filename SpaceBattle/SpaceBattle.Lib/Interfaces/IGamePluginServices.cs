namespace SpaceBattle.Lib;

/// <summary>Resolves dependencies in the game scope at the time a command is created.</summary>
public interface IGamePluginServices
{
    void ExecuteAction(Action execute) => execute();
    ITransactionUndo? Undo { get; }
    T Resolve<T>(string key, params object[] arguments);
}
