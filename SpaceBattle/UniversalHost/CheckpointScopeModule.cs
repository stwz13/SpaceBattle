using Platform.Contracts;
using Platform.Runtime;

internal sealed class CheckpointScopeModule(CheckpointScope scope) : IApplicationModule
{
    public string Id => "host.checkpoints";
    public int SdkVersion => 1;

    public void Configure(IModuleRegistration registration) =>
        registration.ProvideFactory<CheckpointScope, CheckpointScope>(() => scope, Lifetime.Process);
}
