namespace Platform.Runtime;

internal sealed class ThreadStopControl(IServerThread thread) : IThreadStopControl
{
    public void StopImmediately() => thread.HardStop();
    public void Drain() => thread.SoftStop();
    public void UpdateBehaviour(Action behaviour) => thread.UpdateBehaviour(behaviour);
}
