namespace SpaceBattle.Lib;

/// <summary>A pending operation whose lifecycle is managed independently from snapshots.</summary>
public interface ITransientGameCommand : ICommand { }
