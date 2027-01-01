namespace SpaceBattle.Lib;

public interface IGameHostLifecycle
{
    IHostPhase State { get; }
    void BeginMove();
    void Resume();
    void MarkMoved();
    void Stop();
}
