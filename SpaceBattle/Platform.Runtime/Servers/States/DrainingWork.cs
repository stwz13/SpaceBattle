namespace Platform.Runtime;

internal sealed class DrainingWork : IWorkState
{
    public bool Allows(bool continuation, int pending) => continuation && pending > 0;
    public IWorkState Drain() => this;
}
