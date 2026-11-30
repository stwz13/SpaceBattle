using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class ServerLifetime(IServerApplication application) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => application.Start();
    public Task StopAsync(CancellationToken cancellationToken) => application.Stop().WaitAsync(cancellationToken);
}
