namespace SpaceBattle.Lib;

public sealed partial class GameRuntime
{
    public IThreadRemoval? ThreadRemoval { get; internal set; }
    public Task RemoveThread(string id) => Require(ThreadRemoval, nameof(RemoveThread)).RemoveThread(id);
}
