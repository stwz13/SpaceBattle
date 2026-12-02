namespace SpaceBattle.Lib;

public class BurnFuelCommand : ICommand
{
    private readonly IFuelBurnable _object;

    public BurnFuelCommand(IFuelBurnable obj)
    {
        _object = obj ?? throw new ArgumentNullException(nameof(obj));
    }

    public void Execute()
    {
        _object.Fuel = checked(_object.Fuel - FuelConsumption.RequireNonNegative(_object.FuelConsumption));
    }
}
