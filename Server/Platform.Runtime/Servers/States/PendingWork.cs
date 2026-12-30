namespace Platform.Runtime;

internal sealed class PendingWork : IWorkState
{
    public IWorkState Start() => new RunningWork();
}
