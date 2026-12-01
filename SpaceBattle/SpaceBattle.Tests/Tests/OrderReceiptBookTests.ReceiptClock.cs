using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class OrderReceiptBookTests
{
    private sealed class ReceiptClock : TimeProvider
    {
        private long _ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _ticks;
        public void Advance() => _ticks += TimeSpan.FromMinutes(1).Ticks;
    }
}
