using Platform.Contracts;
using System.Text.Json;

public static class ConsoleErrors
{
    private static readonly ErrorChain<ConsoleFailure> Defaults = new([
        new ErrorMapping<ConsoleReport, ConsoleFailure>(report => report.Failure),
        new ErrorMapping<Rejection, ConsoleFailure>(error => new(3, $"Rejection: {error.Reason}")),
        new ErrorMapping<ArgumentException, ConsoleFailure>(error => new(2, "Invalid arguments: " + error.Message)),
        new ErrorMapping<JsonException, ConsoleFailure>(_ => new(2, "Invalid JSON document.")),
        new ErrorMapping<IOException, ConsoleFailure>(error => new(4, "I/O failure: " + error.Message))
    ]);

    public static async Task WithMappings(IEnumerable<IErrorMapper<ConsoleFailure>> handlers, Func<Task> execute)
    {
        try { await execute(); }
        catch (Exception error) when (Defaults.Map(error) is null)
        {
            if (new ErrorChain<ConsoleFailure>(handlers).Map(error) is not { Code: >= 5 and <= 125 } result) throw;
            throw new ConsoleReport(result, error);
        }
    }

    public static async Task<int> RunAsync(Func<Task> execute, TextWriter errors)
    {
        try
        {
            await execute();
            return 0;
        }
        catch (Exception error)
        {
            var result = Defaults.Map(error) ?? new ConsoleFailure(1, $"Host failure: {error.GetType().Name}");
            errors.WriteLine(result.Message);
            return result.Code;
        }
    }
}
