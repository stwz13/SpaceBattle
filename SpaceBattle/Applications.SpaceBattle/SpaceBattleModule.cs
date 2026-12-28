using System.Reflection;
using SpaceBattle.Lib;
using SpaceBattle.Http;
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
        registration.Provide<IBattleTransport, HttpBattleTransport>(Lifetime.Process);
        registration.Provide<IApplicationInstance, SpaceBattleServer>(Lifetime.Process);
    }
}
