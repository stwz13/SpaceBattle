namespace Platform.Runtime;

/// <summary>Runs on the target thread. Select a terminal operation or install a behaviour that reaches one.</summary>
public interface IThreadStopStrategy
{
    void Apply(IThreadStopControl control);
}
