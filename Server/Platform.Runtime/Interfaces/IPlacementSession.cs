namespace Platform.Runtime;

/// <summary>Read-only lifetime of one application binding.</summary>
public interface IPlacementSession
{
    bool IsRunning { get; }
    Task Completion { get; }
}
