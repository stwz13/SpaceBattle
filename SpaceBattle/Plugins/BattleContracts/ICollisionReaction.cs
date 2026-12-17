namespace SpaceBattle.Lib;

/// <summary>Return null to defer to the next reaction. Selection must be free of side effects.</summary>
public interface ICollisionReaction
{
    ICommand? Select(IGameItem source, IGameItem target);
}
