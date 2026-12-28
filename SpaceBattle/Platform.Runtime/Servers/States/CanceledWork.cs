namespace Platform.Runtime;

internal sealed class CanceledWork : IWorkState
{
    public bool Canceled => true;
    public IWorkState Drain() => this;
}
