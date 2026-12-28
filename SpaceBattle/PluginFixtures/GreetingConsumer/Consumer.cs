using Platform.Runtime;
using Greeting.Contracts;
using Platform.Contracts;

namespace GreetingConsumer;

public sealed class Consumer : IApplicationModule
{
    public string Id => "greeting-consumer";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration) =>
        registration.Provide<IApplicationInstance, Display>(Lifetime.Process);
}
