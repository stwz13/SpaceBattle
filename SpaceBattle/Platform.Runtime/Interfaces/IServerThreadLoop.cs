namespace SpaceBattle.Lib;

public interface IServerThreadLoop
{
    bool IsRunning { get; }
    void Step();
    void UpdateBehaviour(Action behaviour);
    void StopImmediately();
    void SwitchToDrain();
}
