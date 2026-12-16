using SpaceBattle.Lib;

namespace SpaceBattle.Plugins.BattlePlayback;

internal sealed class BattleAbortPlugin : IGamePlugin
{
    internal static readonly GamePluginService<BattleAbortRequest> Abort =
        GamePluginService<BattleAbortRequest>.Declare("Plugins.BattleReplay.Abort");

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterService(Abort, _ => new BattleAbortRequest());
        registration.RegisterMacroStep(BattleRoundDependencies.Maintenance, "Plugins.BattleReplay.CheckAbort",
            (services, _) => new CallbackCommand(() =>
            {
                if (services.Resolve<BattleAbortRequest>(Abort.Key).Requested)
                    services.Resolve<ICommand>(BattleMechanicDependencies.Draw).Execute();
            }));
    }
}

internal sealed class BattleAbortRequest
{
    public bool Requested { get; set; }
}
