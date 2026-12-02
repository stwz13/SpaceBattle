using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class StartingFleetHttpTests
{
    private sealed class CappedRefuelSource(IGameItem item) : IRefuelSource
    {
        public int FuelReserve
        {
            get => (int)item.GetProperty(nameof(FuelReserve));
            set => item.SetProperty(nameof(FuelReserve), value);
        }

        public int RefuelAmount => 4;
    }
}
