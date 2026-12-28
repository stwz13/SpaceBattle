namespace Platform.Runtime;

/// <summary>Operations available to a shutdown strategy on the owning thread.</summary>
public interface IThreadStopControl
{
    void StopImmediately();
    void Drain();
    void UpdateBehaviour(Action behaviour);
}
