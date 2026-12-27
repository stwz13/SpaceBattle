using Adapters.Execution;
using Platform.Contracts;

public sealed class SharedConsole(IEnumerable<ISharedCommand> commands, IInstanceAccess instances)
{
    private readonly IReadOnlyDictionary<string, ISharedCommand> _commands =
        commands.ToDictionary(command => command.Name, StringComparer.Ordinal);

    private readonly Dictionary<string, Func<SharedRequest, Task<object>>> _routes = new(StringComparer.Ordinal);

    public void Map(string name, SharedConsole endpoint, CancellationToken stopping) =>
        _routes.Add(name, request =>
        {
            stopping.ThrowIfCancellationRequested();
            return endpoint.Dispatch(request with { Hosted = true });
        });

    private Task<object> Dispatch(SharedRequest input) => _commands[input.Operation].Execute(input, instances);

    public async Task<string> Execute(string line)
    {
        var input = Wire.Read<SharedRequest>(line);
        return Wire.Write(await (input.Transport.Length == 0 ? Dispatch(input) : _routes[input.Transport](input)));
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
