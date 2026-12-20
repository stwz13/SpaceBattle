using Adapters.Execution;
using Platform.Contracts;

public sealed record ManagementContext(Instance Instance, string Subject, ModuleSnapshots Snapshots,
    ICheckpointCodec Codec, IAccess Access, TextWriter Output);

public interface IManagementCommand
{
    string Name { get; }
    void Execute(ManagementContext context, string[] arguments);
}

public sealed class ManagementCommands
{
    private readonly IReadOnlyDictionary<string, IManagementCommand> _commands;

    public ManagementCommands(IManagementCommand[] commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        _commands = commands.ToDictionary(command => command.Name, StringComparer.Ordinal);
    }

    public void Execute(string name, ManagementContext context, string[] arguments)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(arguments);
        if (!_commands.TryGetValue(name, out var command)) throw new ArgumentException("Unknown management operation.");
        command.Execute(context, arguments);
    }
}
