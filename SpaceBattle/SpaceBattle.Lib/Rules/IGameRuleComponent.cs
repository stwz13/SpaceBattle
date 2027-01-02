namespace SpaceBattle.Lib;

public interface IGameRuleComponent
{
    string Category { get; }
    string Name { get; }
    object Parameters { get; }
}
