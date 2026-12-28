using Platform.Runtime;
using Greeting.Contracts;
using Platform.Contracts;

namespace GreetingConsumer;

public sealed class Display(IGreeting greeting) : IApplicationInstance
{
    public Task<IServerSession> StartAsync(IWorkerHost host, string[] arguments)
    {
        Console.WriteLine(greeting.Text);
        return Task.FromResult<IServerSession>(new EmptySession(new CancellationToken(true)));
    }
}
