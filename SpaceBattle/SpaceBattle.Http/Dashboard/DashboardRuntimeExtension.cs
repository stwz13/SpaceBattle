using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class DashboardRuntimeExtension(DashboardMetrics metrics, DashboardOptions options) : IServerExtension
{
    public void Configure(ServerExtensionRegistration registration)
    {
        if (!options.Enabled) return;
        registration.ObserveExecution(metrics.Games);
        registration.AddOptions(metrics.CaptureOptions);
        registration.DecorateLog(log => new MeasuredServerLog(log, metrics));
        registration.WhenRuntimeCreated(metrics.Attach);
    }
}

internal sealed class MeasuredServerLog(ILog inner, DashboardMetrics metrics) : ILog
{
    public void Write(string gameId, Exception error, ErrorAction action, int attempt)
    {
        metrics.RecordError();
        inner.Write(gameId, error, action, attempt);
    }
}
