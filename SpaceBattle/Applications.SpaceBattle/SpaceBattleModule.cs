using System.Reflection;
using Platform.Runtime;
using Platform.Contracts;

namespace Applications.SpaceBattle;

public sealed class SpaceBattleModule : IApplicationModule
{
    public string Id => "spacebattle";
    public int SdkVersion => 1;

    public void Configure(IModuleRegistration registration)
    {
        // HTTP packages use Assembly.LoadFrom and must see the same HTTP contracts.
        Assembly.LoadFrom(Path.Combine(AppContext.BaseDirectory, "SpaceBattle.Http.dll"));
        registration.Provide<IHostedApplication, SpaceBattleServer>(Lifetime.Process);
        registration.Provide<IApplicationInstance, SharedBattleServer>(Lifetime.Process);
    }
}
