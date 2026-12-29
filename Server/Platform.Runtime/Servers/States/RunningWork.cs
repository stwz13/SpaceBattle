namespace Platform.Runtime;

internal sealed class RunningWork : IWorkState
{
    public bool Running => true;
    public bool Allows(bool continuation, int pending) => true;
}
