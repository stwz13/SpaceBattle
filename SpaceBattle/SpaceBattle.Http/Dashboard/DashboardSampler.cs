using System.Diagnostics;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class DashboardSampler(DashboardMetrics metrics, DashboardOptions options) : BackgroundService
{
    private Dictionary<string, WorkerActivity> _workers = new(StringComparer.Ordinal);
    private long _sequence;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Enabled) return;
        using var process = Process.GetCurrentProcess();
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(DashboardMetrics.StepSeconds));
        var previous = ProcessSample.Capture(process);
        var previousGame = default(GameActivity);
        var previousErrors = 0L;
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            var runtime = ReadRuntime(metrics.Runtime);
            var current = ProcessSample.Capture(process);
            var game = metrics.Games.Read();
            var errors = metrics.RuntimeErrors;
            var seconds = Stopwatch.GetElapsedTime(previous.Timestamp, current.Timestamp).TotalSeconds;
            var cpu = 100 * (current.Cpu - previous.Cpu).TotalSeconds / (seconds * Environment.ProcessorCount);
            var quanta = game.Quanta - previousGame.Quanta;
            var messages = game.TimedMessages - previousGame.TimedMessages;
            var busy = runtime?.Workers.Where(worker => worker.BusyPct.HasValue).Select(worker => worker.BusyPct!.Value).ToArray();
            metrics.Publish(new(++_sequence, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), seconds, Math.Clamp(cpu, 0, 100),
                current.RssBytes, current.PrivateBytes, GC.GetTotalMemory(false), current.Gc0 - previous.Gc0,
                current.Gc1 - previous.Gc1, current.Gc2 - previous.Gc2, (current.GcPause - previous.GcPause).TotalMilliseconds,
                ThreadPool.ThreadCount, ThreadPool.PendingWorkItemCount, metrics.Http.InFlight, metrics.Http.TakeInterval(),
                game.Commands - previousGame.Commands, quanta, game.Overruns - previousGame.Overruns,
                AverageMs(game.ElapsedTicks - previousGame.ElapsedTicks, quanta), messages,
                AverageMs(game.WaitTicks - previousGame.WaitTicks, messages), runtime?.Workers.Sum(worker => worker.QueueDepth) ?? 0,
                busy is { Length: > 0 } ? busy.Average() : null, errors - previousErrors), runtime);
            previous = current;
            previousGame = game;
            previousErrors = errors;
        }
    }

    private DashboardRuntime? ReadRuntime(IGameRuntime? runtime)
    {
        if (runtime is null) return null;
        var games = runtime.Games.Select(host => (Host: host, Thread: host.Thread)).ToArray();
        var members = runtime.Server.Threads;
        var workerIds = members.ToDictionary(member => member.Thread, member => member.Id);
        var gamesByThread = games.Where(game => game.Host.State is GameHostState.Running or GameHostState.Moving)
            .ToLookup(game => game.Thread);
        var readings = new Dictionary<string, WorkerActivity>(StringComparer.Ordinal);
        var workers = members.Select(member =>
        {
            var thread = member.Thread as ServerThread;
            var reading = thread?.Measurements?.Read();
            double? busy = null;
            if (reading is { } observed)
            {
                readings.Add(member.Id, observed);
                if (_workers.TryGetValue(member.Id, out var previous) && observed.Timestamp > previous.Timestamp)
                    busy = Math.Clamp(100d * (observed.BusyTicks - previous.BusyTicks) / (observed.Timestamp - previous.Timestamp), 0, 100);
            }
            var state = member.Completion switch
            {
                { IsFaulted: true } => "Faulted",
                { IsCompleted: true } => "Stopped",
                null => "Created",
                _ => thread is { IsStopping: true } ? "Stopping" : "Running"
            };
            return new DashboardWorker(member.Id, member.Thread.ThreadId, state, thread?.InboxDepth,
                busy, reading?.InboxCommands, reading?.ScheduledCommands, reading?.Rejected, gamesByThread[member.Thread].Count());
        }).ToArray();
        _workers = readings;
        var serverState = runtime.Server.IsRunning ? "Running"
            : workers.Any(worker => worker.State is "Running" or "Stopping") ? "Stopping"
            : workers.Any(worker => worker.State is "Stopped" or "Faulted") ? "Stopped" : "Created";
        return new(serverState, runtime.Server.ThreadCount, workers, games.Select(game =>
        {
            var state = game.Host.State;
            var reading = (game.Host.Game as ManagedGame)?.Measurements?.Read();
            return new DashboardGame(game.Host.Id, state.ToString(),
                state is GameHostState.Running or GameHostState.Moving ? workerIds.GetValueOrDefault(game.Thread) : null,
                reading?.Pending, reading?.Commands, reading?.Quanta, reading?.Overruns,
                reading is { } active ? AverageMs(active.ElapsedTicks, active.Quanta) : null,
                reading is { } messages ? AverageMs(messages.WaitTicks, messages.TimedMessages) : null,
                reading?.TimedMessages);
        }).OrderBy(game => game.Id, StringComparer.Ordinal).ToArray());
    }

    private static double? AverageMs(long ticks, long count) => count == 0 ? null : ticks * 1000d / Stopwatch.Frequency / count;

    private readonly record struct ProcessSample(long Timestamp, TimeSpan Cpu, long RssBytes, long PrivateBytes,
        int Gc0, int Gc1, int Gc2, TimeSpan GcPause)
    {
        public static ProcessSample Capture(Process process)
        {
            process.Refresh();
            return new(Stopwatch.GetTimestamp(), process.TotalProcessorTime, process.WorkingSet64, process.PrivateMemorySize64,
                GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2), GC.GetTotalPauseDuration());
        }
    }
}
