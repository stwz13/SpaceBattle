using ICommand = Platform.Runtime.ICommand;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyBoundedLoadRouting : ICommand
{
    private readonly double _tolerance;
    private readonly int _probes;

    public RegisterIoCDependencyBoundedLoadRouting(double tolerance, int probes = 16)
    {
        if (double.IsNaN(tolerance) || tolerance < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance), "The tolerance must not be negative.");
        }
        ArgumentOutOfRangeException.ThrowIfLessThan(probes, 1);
        _tolerance = tolerance;
        _probes = probes;
    }

    public void Execute() => new RegisterIoCDependencyGameRouting(
        (ring, meter) => new BoundedLoadRouter<ICommandTarget>(ring, meter, _tolerance, _probes)).Execute();
}
