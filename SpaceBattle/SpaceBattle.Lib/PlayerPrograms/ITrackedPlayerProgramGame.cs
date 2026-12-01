namespace SpaceBattle.Lib;

public interface ITrackedPlayerProgramGame : IPlayerProgramGame
{
    Guid? SendOrderWithReceipt(PlayerIdentity player, ProgramOrder order);
}
