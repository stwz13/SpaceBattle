using System.Collections.Concurrent;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins.PlayerMatchmaking;

internal sealed class MatchFleetGrant : IPlayerCommandGrant, IBattleExtension
{
    private readonly ConcurrentDictionary<string, (string First, string Second)> _rosters = new(StringComparer.Ordinal);

    public void Add(string game, string first, string second) => _rosters[game] = (first, second);

    public bool Allows(IAuthenticatedMessage message) =>
        message.Command == FleetOrderCommand.Name &&
        _rosters.TryGetValue(message.GameId, out var roster) &&
        (message.PlayerId == roster.First || message.PlayerId == roster.Second);

    public void Configure(BattleExtensionRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        registration.AddOptions(options => options.Authorization.CommandGrants = [.. options.Authorization.CommandGrants, this]);
        registration.OnGameReleased(game => _rosters.TryRemove(game, out _));
    }
}
