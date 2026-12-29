using Platform.Contracts;

namespace Platform.Tests;

public sealed class SharedCommandProbe : IApplicationModule, ISharedCommand
{
    public string Id => "tests.shared.command";
    public int SdkVersion => 1;
    public string Name => "identify";

    public void Configure(IModuleRegistration registration)
    {
        registration.Provide<ISharedCommand, SharedCommandProbe>(Lifetime.Process, multiple: true);
        registration.Provide<IAccess, Adapters.Execution.LocalAccess>(Lifetime.Process);
    }

    public Task<object> Execute(SharedRequest input, IInstanceAccess instances) => Task.FromResult<object>(input.Target);
}
