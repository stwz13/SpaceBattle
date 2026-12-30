using Greeting.Contracts;
using Platform.Contracts;

namespace GreetingProvider;

public sealed class Provider : IApplicationModule
{
    public string Id => "greeting-provider";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration) =>
        registration.Provide<IGreeting, Welcome>(Lifetime.Process);
}
