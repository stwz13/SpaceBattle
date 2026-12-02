using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class AutopilotBattles(IServerApplication server, IBattleObservationReader? observation)
{
    private readonly IServerApplication _server = server ?? throw new ArgumentNullException(nameof(server));

    public bool Available => observation is not null;

    public async Task<AutopilotTarget?> Find(PlayerIdentity player, CancellationToken cancellationToken)
    {
        var host = _server.Runtime.Games.FirstOrDefault(game => game.Id == player.GameId);
        if (host is null) return null;
        var target = new AutopilotTarget(player with { CanTransfer = false }, host, host.Game);
        return await IsActive(target, cancellationToken) ? target : null;
    }

    public async Task<bool> IsActive(AutopilotTarget target, CancellationToken cancellationToken)
    {
        if (observation is null || !target.IsCurrent) return false;
        var state = await observation.Read(target.Player.GameId, cancellationToken);
        return target.IsCurrent && state is { Archived: false, Progress: { HasStarted: true, IsFinished: false } };
    }
}
