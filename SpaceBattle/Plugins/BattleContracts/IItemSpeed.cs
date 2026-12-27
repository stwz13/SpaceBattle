namespace SpaceBattle.Lib;

public interface IItemSpeed
{
    /// <summary>Return null to defer to the next provider. Zero means stationary.</summary>
    int? Read(IGameItem item);
}
