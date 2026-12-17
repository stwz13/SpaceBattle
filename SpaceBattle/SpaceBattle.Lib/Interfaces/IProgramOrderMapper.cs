namespace SpaceBattle.Lib;

/// <summary>Maps a validated order to a game command. The sender owns the game and player identity.</summary>
public interface IProgramOrderMapper
{
    ProgramOrderPayload Map(PlayerIdentity player, ProgramOrder order);
}
