namespace SpaceBattle.Lib;

public sealed partial class GameRuntime
{
    internal IThreadRemoval? ThreadRemoval { get; set; }
    public Task RemoveThread(string id) => Require(ThreadRemoval, nameof(RemoveThread)).RemoveThread(id);
}
