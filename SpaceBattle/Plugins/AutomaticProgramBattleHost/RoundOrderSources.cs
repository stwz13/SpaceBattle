using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal sealed class RoundOrderSources(IHumanRoundOrders humans, IOrderSource automatic,
    IReadOnlyDictionary<string, IOrderSource>? external = null)
{
    private readonly IOrderSource _automatic = automatic ?? throw new ArgumentNullException(nameof(automatic));
    private readonly IOrderSource _manual = new ProgramOrderSource(async (player, token) =>
        await humans.Read(player.PlayerId, token).ConfigureAwait(false));

    private readonly IReadOnlyDictionary<string, IOrderSource> _external = external ?? new Dictionary<string, IOrderSource>();

    public bool RequiresUpload(string player) => !humans.IsHuman(player) && !_external.ContainsKey(player);

    public IOrderSource For(PlayerIdentity player) => humans.IsHuman(player.PlayerId)
        ? _manual : _external.GetValueOrDefault(player.PlayerId, _automatic);
}
