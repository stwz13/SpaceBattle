internal sealed class ManagementCommands
{
    private readonly Dictionary<string, Action<string[]>> _commands = new(StringComparer.Ordinal);

    public void Register(string name, Action<string[]> command) => _commands.Add(name, command);

    public void Execute(string name, string[] arguments)
    {
        if (!_commands.TryGetValue(name, out var execute)) throw new ArgumentException("Unknown management operation.");
        execute(arguments);
    }
}
