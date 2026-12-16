namespace SpaceBattle.Lib;

internal static class FuelConsumption
{
    public static int RequireNonNegative(int amount) => amount >= 0
        ? amount : throw new InvalidOperationException("Fuel consumption cannot be negative.");
}
