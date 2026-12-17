namespace SpaceBattle.Lib;

// Wire compatibility for callers using the original constructors without a mapper.
internal static class LegacyProgramOrders
{
    internal static IProgramOrderMapper Mapper { get; } = new NamedProgramOrderMapper("FleetOrder");
}
