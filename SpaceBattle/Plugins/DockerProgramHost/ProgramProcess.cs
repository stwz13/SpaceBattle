using System.Diagnostics;
using System.Text;

namespace SpaceBattle.Http;

internal sealed class ProgramProcess(TimeSpan drainTimeout, Func<ProcessStartInfo, Process?> launch) : IProgramProcessDiagnostics
{
    private Process Start(string executable, IEnumerable<string> arguments)
    {
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(false)
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        return launch(start) ?? throw new InvalidOperationException("The container client could not start.");
    }

    public async Task<(int ExitCode, string Output)> Run(string executable, IEnumerable<string> arguments, string input,
        int outputLimit, CancellationToken cancellationToken)
    {
        var result = await RunCore(executable, arguments, input, outputLimit, DiscardError, cancellationToken);
        return (result.ExitCode, result.Output);
    }

    public Task<(int ExitCode, string Output, string Error)> RunWithError(string executable,
        IEnumerable<string> arguments, string input, int outputLimit, CancellationToken cancellationToken) =>
        RunCore(executable, arguments, input, outputLimit, ReadError, cancellationToken);

    private async Task<(int ExitCode, string Output, string Error)> RunCore(string executable,
        IEnumerable<string> arguments, string input, int outputLimit,
        Func<Stream, CancellationToken, Task<string>> readError, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var process = Start(executable, arguments);
        var write = Write(process, input, cancellationToken);
        var errors = readError(process.StandardError.BaseStream, cancellationToken);
        try
        {
            var output = await BoundedProgramInput.Read(process.StandardOutput.BaseStream, outputLimit, cancellationToken);
            await Task.WhenAll(write, errors, process.WaitForExitAsync(cancellationToken));
            return (process.ExitCode, output, await errors);
        }
        finally
        {
            if (!process.HasExited)
            {
                try { process.Kill(entireProcessTree: true); }
                catch (InvalidOperationException) when (process.HasExited) { }
            }
            var drain = Task.WhenAll(write, errors);
            await Task.WhenAny(drain, Task.Delay(drainTimeout));
            _ = drain.Exception;
        }
    }

    private static async Task<string> DiscardError(Stream stream, CancellationToken cancellationToken)
    {
        await stream.CopyToAsync(Stream.Null, cancellationToken);
        return string.Empty;
    }

    private static async Task<string> ReadError(Stream stream, CancellationToken cancellationToken)
    {
        // Keep only the diagnostic prefix while letting the child write any amount to stderr.
        var prefix = new byte[256];
        var size = await stream.ReadAtLeastAsync(prefix, prefix.Length, false, cancellationToken);
        await stream.CopyToAsync(Stream.Null, cancellationToken);
        return Encoding.UTF8.GetString(prefix, 0, size);
    }

    private static async Task Write(Process process, string input, CancellationToken cancellationToken)
    {
        try
        {
            using var writer = process.StandardInput;
            await writer.WriteAsync(input.AsMemory(), cancellationToken);
        }
        catch (IOException) { }
    }
}
