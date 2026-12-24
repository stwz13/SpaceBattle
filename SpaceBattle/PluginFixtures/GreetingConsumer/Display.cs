using Greeting.Contracts;
using Platform.Contracts;

namespace GreetingConsumer;

public sealed class Display(IGreeting greeting) : IHostedApplication
{
    public void Run(string[] arguments) => Console.WriteLine(greeting.Text);
}
