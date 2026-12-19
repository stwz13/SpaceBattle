namespace Platform.Runtime;

internal sealed class CreatedServerState : OpenServerState
{
    public static readonly CreatedServerState Instance = new();

    public override bool IsRunning => false;

    public override void Start(IServerContext server)
    {
        server.SpawnInitialThreads();
        server.RunThreads();
        server.Become(RunningServerState.Instance);
    }

    public override IServerThread AddThread(IServerContext server) => server.Spawn();
}
