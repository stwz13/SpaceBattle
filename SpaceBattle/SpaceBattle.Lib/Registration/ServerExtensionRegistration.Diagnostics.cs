namespace SpaceBattle.Lib;

public sealed partial class ServerExtensionRegistration
{
    private readonly List<Func<ILog, ILog>> _logDecorators = [];
    private GameMeasurements? _gameDiagnostics;
    private Action<IGameRuntime>? _runtimeCreated;

    public void ObserveExecution(GameMeasurements measurements) =>
        _gameDiagnostics = measurements ?? throw new ArgumentNullException(nameof(measurements));

    public void DecorateLog(Func<ILog, ILog> decorate) =>
        _logDecorators.Add(decorate ?? throw new ArgumentNullException(nameof(decorate)));

    public void WhenRuntimeCreated(Action<IGameRuntime> callback) =>
        _runtimeCreated += callback ?? throw new ArgumentNullException(nameof(callback));

    internal ILog WrapLog(ILog log) => _logDecorators.Aggregate(log, (inner, decorate) => decorate(inner));
    internal void NotifyRuntimeCreated(IGameRuntime runtime) => _runtimeCreated?.Invoke(runtime);

    internal void ApplyDiagnostics(ServerOptions options)
    {
        if (_gameDiagnostics is not { } diagnostics) return;
        var createQueue = GameQueues ?? (() => new GameQueue());
        GameQueues = () => new ObservedGameQueue(createQueue(), new GameMeasurements(options.QuantumMilliseconds, diagnostics));
        ThreadLoops ??= new ObservedWorkerLoopFactory();
    }
}
