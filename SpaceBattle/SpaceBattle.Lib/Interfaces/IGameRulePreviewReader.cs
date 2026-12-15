namespace SpaceBattle.Lib;

public interface IGameRulePreviewReader
{
    GameRulePreview Read(GameRulesProposal proposal);
}
