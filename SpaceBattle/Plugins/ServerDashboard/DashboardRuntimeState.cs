using SpaceBattle.Lib;

namespace SpaceBattle.Dashboard;

internal static class DashboardRuntimeState
{
    private static readonly IReadOnlyDictionary<TaskStatus, string> CompletedWorkers = new Dictionary<TaskStatus, string>
    {
        [TaskStatus.Faulted] = "Faulted",
        [TaskStatus.RanToCompletion] = "Stopped",
        [TaskStatus.Canceled] = "Stopped"
    };

    public static string Worker(ICommandTarget thread, Task? completion)
    {
        if (completion is null) return "Created";
        return CompletedWorkers.GetValueOrDefault(completion.Status) ?? (thread.IsStopping ? "Stopping" : "Running");
    }

    public static string Server(bool running, IEnumerable<DashboardWorker> workers)
    {
        if (running) return "Running";
        if (workers.Any(worker => worker.State is "Running" or "Stopping")) return "Stopping";
        return workers.Any(worker => worker.State is "Stopped" or "Faulted") ? "Stopped" : "Created";
    }
}
