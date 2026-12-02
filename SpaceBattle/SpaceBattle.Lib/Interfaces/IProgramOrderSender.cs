namespace SpaceBattle.Lib;

public interface IProgramOrderSender
{
    void SendOrder(PlayerIdentity player, ProgramOrder order);
}
