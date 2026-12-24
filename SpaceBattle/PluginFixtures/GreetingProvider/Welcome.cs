using Greeting.Contracts;

namespace GreetingProvider;

public sealed class Welcome : IGreeting { public string Text => "Hello"; }
