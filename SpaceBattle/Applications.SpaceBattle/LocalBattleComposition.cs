using Platform.Runtime;
using SpaceBattle.Lib;

namespace Applications.SpaceBattle;

internal sealed class LocalBattleComposition : IBattleProfile, IPlayerTokenValidator
{
    public BattleSetup Prepare(IBattleBinding binding, string[] arguments, ResourceGroup resources) =>
        new(new BattleOptions { World = new WorldOptions { Games = arguments } }, [binding],
            GameInputFacade.Default, _ => this);

    public Task<PlayerIdentity> Validate(string token) =>
        throw new UnauthorizedAccessException("Local sessions have no token issuer.");
}
