namespace SpaceBattle.Lib;

public class HardStopServerCommand : ICommand
{
    private readonly IExecutionLifetime _server;

    public HardStopServerCommand(IExecutionLifetime server)
    {
        ArgumentNullException.ThrowIfNull(server);
        _server = server;
    }

    public void Execute() => _ = _server.HardStop();
}
