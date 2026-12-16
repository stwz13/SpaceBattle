using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class RoundOrderSources(IHumanRoundOrders humans, IOrderSource automatic)
{
    private readonly IOrderSource _automatic = automatic ?? throw new ArgumentNullException(nameof(automatic));
    private readonly IOrderSource _manual = new ProgramOrderSource(async (player, token) =>
        await humans.Read(player.PlayerId, token).ConfigureAwait(false));

    public IOrderSource For(PlayerIdentity player) => humans.IsHuman(player.PlayerId) ? _manual : _automatic;
}
