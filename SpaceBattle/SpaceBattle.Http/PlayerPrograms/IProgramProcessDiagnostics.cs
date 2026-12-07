namespace SpaceBattle.Http;

public interface IProgramProcessDiagnostics : IProgramProcess
{
    Task<(int ExitCode, string Output, string Error)> RunWithError(string executable, IEnumerable<string> arguments,
        string input, int outputLimit, CancellationToken cancellationToken);
}
