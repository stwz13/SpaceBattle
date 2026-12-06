namespace SpaceBattle.Http;

public interface IProgramProcess
{
    Task<(int ExitCode, string Output)> Run(string executable, IEnumerable<string> arguments, string input,
        int outputLimit, CancellationToken cancellationToken);

    async Task<(int ExitCode, string Output, string Error)> RunWithError(string executable, IEnumerable<string> arguments,
        string input, int outputLimit, CancellationToken cancellationToken)
    {
        var (exitCode, output) = await Run(executable, arguments, input, outputLimit, cancellationToken);
        return (exitCode, output, "");
    }
}
