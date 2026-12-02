namespace SpaceBattle.Lib;

public class RefuelCommand : ICommand
{
    private readonly IRefuelTarget _target;
    private readonly IRefuelSource _source;

    public RefuelCommand(IRefuelTarget target, IRefuelSource source)
    {
        _target = target ?? throw new ArgumentNullException(nameof(target));
        _source = source ?? throw new ArgumentNullException(nameof(source));
    }

    public void Execute()
    {
        var limit = _source.RefuelAmount;
        var reserve = _source.FuelReserve;
        if (limit < 0 || reserve < 0)
            throw new InvalidOperationException("The refuelling limit and fuel reserve cannot be negative.");

        var amount = Math.Min(limit, reserve);
        _target.Fuel = checked(_target.Fuel + amount);
        _source.FuelReserve = reserve - amount;
    }
}
