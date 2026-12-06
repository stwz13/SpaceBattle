namespace SpaceBattle.Lib;

internal interface IAutomaticProgramBattleState
{
    IReadOnlyDictionary<string, PlayerProgram> SavePrograms();
    void RestorePrograms(IReadOnlyDictionary<string, PlayerProgram> saved);
}
