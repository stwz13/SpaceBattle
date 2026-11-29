namespace SpaceBattle.Lib;

internal interface IMovementOperationControl
{
    void Stop(IGameItem item);
    void StopAll();
}
