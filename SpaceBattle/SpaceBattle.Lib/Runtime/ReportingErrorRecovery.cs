namespace SpaceBattle.Lib;

internal sealed class ReportingErrorRecovery(IErrorRecovery inner, Action start, Action<Exception?> complete) : IErrorRecovery
{
    private readonly IErrorRecovery _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly Action _start = start ?? throw new ArgumentNullException(nameof(start));
    private readonly Action<Exception?> _complete = complete ?? throw new ArgumentNullException(nameof(complete));

    public void Execute(Action execute)
    {
        Exception? lastError = null;
        _start();
        try
        {
            _inner.Execute(() =>
            {
                try
                {
                    execute();
                    lastError = null;
                }
                catch (Exception error)
                {
                    lastError = error;
                    throw;
                }
            });
        }
        catch (Exception error)
        {
            lastError ??= error;
            throw;
        }
        finally { _complete(lastError); }
    }
}
