using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed record DashboardPoint(long Sequence, long At, double Seconds, double CpuPct, long RssBytes,
    long PrivateBytes, long ManagedBytes, int Gc0, int Gc1, int Gc2, double GcPauseMs, int PoolThreads, long PoolQueue,
    int InFlight, HttpInterval?[] Http, long GameCommands, long Quanta, long Overruns, double? QuantumMs,
    long TimedMessages, double? WaitMs, int QueueDepth, double? WorkerBusyPct, long RuntimeErrors);

internal sealed record DashboardWorker(string Id, int ThreadId, string State, int? QueueDepth, double? BusyPct,
    long? InboxCommands, long? ScheduledCommands, long? Rejected, int Games);

internal sealed record DashboardGame(string Id, string State, string? Worker, int? QueueDepth, long? Commands,
    long? Quanta, long? Overruns, double? QuantumMs, double? WaitMs, long? TimedMessages);

internal sealed record DashboardRuntime(string State, int ThreadCount, DashboardWorker[] Workers, DashboardGame[] Games);

internal sealed record DashboardSnapshot(string Epoch, int StepSeconds, int InboxCapacity, int QuantumBudgetMs,
    string QueueMode, int LogicalProcessors, long StartedAt, string[] Routes, double[] BucketLimitsMs,
    DashboardRuntime? Runtime, DashboardPoint[] Points);

internal sealed class DashboardMetrics(ServerOptions options)
{
    public const int StepSeconds = 2;
    private const int RetainedPoints = 3600 / StepSeconds;
    private ServerOptions _options = options;
    private readonly object _gate = new();
    private readonly Queue<DashboardPoint> _points = new(RetainedPoints);
    private readonly string _epoch = Guid.NewGuid().ToString("N");
    private readonly long _startedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    private IGameRuntime? _runtime;
    private DashboardRuntime? _publishedRuntime;
    private long _runtimeErrors;

    public HttpMeasurements Http { get; } = new();
    public GameMeasurements Games { get; } = new();
    public IGameRuntime? Runtime => Volatile.Read(ref _runtime);
    public long RuntimeErrors => Interlocked.Read(ref _runtimeErrors);

    public void Attach(IGameRuntime runtime) => Volatile.Write(ref _runtime, runtime);
    public void CaptureOptions(ServerOptions configured) => Volatile.Write(ref _options, configured);
    public void RecordError() => Interlocked.Increment(ref _runtimeErrors);

    public void Publish(DashboardPoint point, DashboardRuntime? runtime)
    {
        lock (_gate)
        {
            if (_points.Count == RetainedPoints) _points.Dequeue();
            _points.Enqueue(point);
            _publishedRuntime = runtime;
        }
    }

    public DashboardSnapshot Read(int minutes, string? epoch, long after, long? until)
    {
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var end = Math.Clamp(until ?? now, 0, now);
        var cutoff = end - minutes * 60_000L;
        var configured = Volatile.Read(ref _options);
        lock (_gate)
        {
            var sequence = epoch == _epoch ? after : 0;
            return new(_epoch, StepSeconds, configured.InboxCapacity, configured.QuantumMilliseconds,
                configured.PriorityQueues ? "priority" : "fifo", Environment.ProcessorCount, _startedAt, Http.Routes,
                HttpMeasurements.BucketLimitsMs, _publishedRuntime,
                _points.Where(point => point.At >= cutoff && point.At <= end && point.Sequence > sequence).ToArray());
        }
    }
}
