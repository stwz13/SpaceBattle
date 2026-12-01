using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class ExternalChargeReceiver(IGameItem item) : IExternalChargeReceiver
{
    public void Receive(int charge) => item.SetProperty("Received", charge);
}
