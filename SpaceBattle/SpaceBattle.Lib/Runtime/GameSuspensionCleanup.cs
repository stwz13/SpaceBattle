namespace SpaceBattle.Lib;

internal sealed class GameSuspensionCleanup
{
    public Task Pending { get; private set; } = Task.CompletedTask;

    public void Collect(List<Task> tasks)
    {
        if (!Pending.IsCompleted) tasks.Add(Pending);
        if (tasks.Count > 0) Pending = Task.WhenAll(tasks);
    }
}
