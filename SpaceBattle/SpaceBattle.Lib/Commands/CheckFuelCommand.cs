namespace SpaceBattle.Lib;

public class CheckFuelCommand : ICommand
{
    private readonly IFuelCheckable _object;

    public CheckFuelCommand(IFuelCheckable obj)
    {
        _object = obj ?? throw new ArgumentNullException(nameof(obj));
    }

    public void Execute()
    {
        if (_object.Fuel < FuelConsumption.RequireNonNegative(_object.FuelConsumption))
        {
            throw new InvalidOperationException("Not enough fuel to move.");
        }
    }
}
