using Platform.Runtime;
using Platform.Contracts;

namespace HostedProbe;

public sealed class Probe : IApplicationInstance, IAsyncDisposable
{
    public Task<IServerSession> StartAsync(IWorkerHost host, string[] arguments)
    {
        Console.WriteLine(string.Join("|", arguments));
        return Task.FromResult<IServerSession>(new EmptySession(new CancellationToken(true)));
    }
    public ValueTask DisposeAsync() => new(Console.Out.WriteLineAsync("released"));
}
