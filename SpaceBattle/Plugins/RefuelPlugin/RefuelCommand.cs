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

    /// <summary>
    /// Transfers fuel between the two participants. If either balance write fails,
    /// both balances retain their original values for participants that honor their setter contracts.
    /// </summary>
    public void Execute()
    {
        var limit = _source.RefuelAmount;
        var reserve = _source.FuelReserve;
        if (limit < 0 || reserve < 0)
            throw new InvalidOperationException("The refuelling limit and fuel reserve cannot be negative.");

        var amount = Math.Min(limit, reserve);
        var fuel = _target.Fuel;
        _target.Fuel = checked(fuel + amount);
        try
        {
            _source.FuelReserve = reserve - amount;
        }
        catch (Exception debitError)
        {
            try { _target.Fuel = fuel; }
            catch (Exception rollbackError) { throw new TransactionRollbackException(debitError, [rollbackError]); }
            throw;
        }
    }
}
