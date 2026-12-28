using Platform.Runtime;
using SpaceBattle.Lib;

namespace Applications.SpaceBattle;

internal sealed class LocalBattleComposition : IBattleComposition, IPlayerTokenValidator
{
    public PreparedBattle Prepare(IBattleBinding binding, string[] arguments, ResourceGroup resources, Action requestStop)
    {
        var options = new BattleOptions { World = new WorldOptions { Games = arguments } };
        var app = BattleComposition.Create(binding, options, null, null, null, [binding],
            GameInputFacade.Default, null, _ => this);
        return new PreparedBattle(app, (_, _) => throw new KeyNotFoundException("Unknown destination."), []);
    }

    public Task<PlayerIdentity> Validate(string token) =>
        throw new UnauthorizedAccessException("Local sessions have no token issuer.");
}
