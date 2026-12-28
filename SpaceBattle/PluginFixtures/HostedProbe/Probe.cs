using Platform.Runtime;
using Platform.Contracts;

namespace HostedProbe;

public sealed class Probe : IApplicationInstance, IAsyncDisposable
{
    public Task<IServerSession> StartAsync(IWorkerHost host, string[] arguments)
    {
        Console.WriteLine(string.Join("|", arguments));
        return Task.FromResult<IServerSession>(new ProbeSession(host.Workers, new CancellationToken(arguments.Contains("--urls"))));
    }
    public ValueTask DisposeAsync() => new(Console.Out.WriteLineAsync("released"));
}
