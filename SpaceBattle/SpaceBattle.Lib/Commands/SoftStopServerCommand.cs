namespace SpaceBattle.Lib;

public class SoftStopServerCommand : ICommand
{
    private readonly IExecutionLifetime _server;

    public SoftStopServerCommand(IExecutionLifetime server)
    {
        ArgumentNullException.ThrowIfNull(server);
        _server = server;
    }

    public void Execute() => _ = _server.SoftStop();
}
