using Adapters.Execution;
using Platform.Contracts;

public sealed class SharedConsole(IEnumerable<ISharedCommand> commands, IInstanceAccess instances)
{
    private readonly IReadOnlyDictionary<string, ISharedCommand> _commands =
        commands.ToDictionary(command => command.Name, StringComparer.Ordinal);

    public async Task<string> Execute(string line)
    {
        var input = Wire.Read<SharedRequest>(line);
        return Wire.Write(await _commands[input.Operation].Execute(input, instances));
    }

    public async Task Run(TextReader input, TextWriter output, CancellationToken stopping)
    {
        while (!stopping.IsCancellationRequested)
        {
            string? line;
            try { line = await Task.Run(input.ReadLine).WaitAsync(stopping); }
            catch (OperationCanceledException) when (stopping.IsCancellationRequested) { return; }
            if (line is null) return;
            string reply;
            try { reply = await Execute(line); }
            catch (Exception error) { reply = Wire.Write(new { Error = error.GetType().Name }); }
            await output.WriteLineAsync(reply);
        }
    }
}
