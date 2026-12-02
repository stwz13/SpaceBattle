namespace SpaceBattle.Lib;

public interface ITrackedProgramOrderSender : IProgramOrderSender
{
    Guid? SendOrderWithReceipt(PlayerIdentity player, ProgramOrder order);
}
