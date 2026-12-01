using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class ShareChargeCommand(IExternalCharge source, IExternalChargeReceiver target) : ICommand
{
    public void Execute() => target.Receive(source.Charge);
}
