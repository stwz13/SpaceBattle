namespace SpaceBattle.Lib;

public interface IGameAdmission
{
    int Available { get; }
    void Submit(IGameRunner owner, Func<IGameRunner, bool> submit);
}
