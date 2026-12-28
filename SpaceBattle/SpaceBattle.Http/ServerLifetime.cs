using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class ServerLifetime(IBattleApplication application) : IHostedService
{
    private readonly IBattleApplication _application = application ?? throw new ArgumentNullException(nameof(application));

    public Task StartAsync(CancellationToken cancellationToken) => _application.Start();
    public Task StopAsync(CancellationToken cancellationToken) => _application.Stop().WaitAsync(cancellationToken);
}
