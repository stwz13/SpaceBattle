using Platform.Runtime;
using Platform.Contracts;

namespace Applications.SpaceBattle;

public sealed class SpaceBattleModule : IApplicationModule
{
    public string Id => "spacebattle";
    public int SdkVersion => 1;

    public void Configure(IModuleRegistration registration) =>
        registration.Provide<IApplicationInstance, SpaceBattleApplication>(Lifetime.Process);
}
