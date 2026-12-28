using Platform.Contracts;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace Transports.SpaceBattleHttp;

public sealed class HttpTransportModule : IApplicationModule
{
    public string Id => "spacebattle.http";
    public int SdkVersion => 1;

    public void Configure(IModuleRegistration registration) =>
        registration.Provide<IBattleComposition, HttpBattleTransport>(Lifetime.Process);
}
