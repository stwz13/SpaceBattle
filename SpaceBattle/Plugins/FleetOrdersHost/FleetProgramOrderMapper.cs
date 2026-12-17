namespace SpaceBattle.Lib;

public sealed class FleetProgramOrderMapper() : NamedProgramOrderMapper(FleetOrderCommand.Name)
{
    public static T CreateLegacy<T>(Func<T> construct) =>
        LegacyProgramOrders.Create(new FleetProgramOrderMapper(), construct);
}
