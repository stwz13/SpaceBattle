namespace SpaceBattle.Lib;

public class StartServerCommand : ICommand
{
    private readonly IExecutionLifetime _server;

    public StartServerCommand(IExecutionLifetime server)
    {
        ArgumentNullException.ThrowIfNull(server);
        _server = server;
    }

    public void Execute() => _server.Start();
}
