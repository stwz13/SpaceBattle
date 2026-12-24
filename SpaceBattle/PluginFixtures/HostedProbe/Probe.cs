using Platform.Contracts;

namespace HostedProbe;

public sealed class Probe : IHostedApplication, IAsyncDisposable
{
    public void Run(string[] arguments) => Console.WriteLine(string.Join("|", arguments));
    public ValueTask DisposeAsync() => new(Console.Out.WriteLineAsync("released"));
}
