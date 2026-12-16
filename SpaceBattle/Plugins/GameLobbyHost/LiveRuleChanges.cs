using System.Collections.Frozen;
using System.Runtime.CompilerServices;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class LiveRuleChanges(IGameRegistry games, Func<GameActionRules, GameRulePlan> prepare,
    IGameRuleValidation validation, Func<GameRuleRuntimeState> readConfiguration, Action<GameRulePlan, bool> install,
    IRuleConfirmationPolicy policy)
{
    private readonly ConditionalWeakTable<IManagedGameHost, LiveRuleProposal> _rooms = new();

    public async Task<Guid> Propose(string id, string player, GameActionRules proposed)
    {
        var revision = Guid.NewGuid();
        await InGame(id, player, (game, current) =>
        {
            var rules = proposed.Parameters.Count == 0
                ? new GameActionRules(proposed.Actions.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray()),
                    current.Rules!.Parameters, proposed.Plugins, proposed.AvailableActions)
                : proposed;
            validation.Validate(rules.Parameters);
            validation.ValidateRoster(rules.Parameters, current.Participants);
            var plan = prepare(rules);
            _rooms.Remove(game);
            _rooms.Add(game, new LiveRuleProposal(revision, plan));
        });
        return revision;
    }

    public async Task<object> Current(string id, string player)
    {
        object? result = null;
        await InGame(id, player, (game, current) =>
        {
            result = _rooms.TryGetValue(game, out var draft)
                ? new { revision = (Guid?)draft.Revision, rules = draft.Plan.Rules, activePackages = current.Packages, confirmedBy = draft.Confirmed.Order().ToArray() }
                : new { revision = (Guid?)null, rules = current.Rules!, activePackages = current.Packages, confirmedBy = Array.Empty<string>() };
        });
        return result!;
    }

    public Task Confirm(string id, string player, Guid revision) => InGame(id, player, (game, _) =>
        Find(game, revision).Confirmed.Add(player));

    public Task Apply(string id, string player, Guid revision) => InGame(id, player, (game, current) =>
    {
        var room = Find(game, revision);
        if (!policy.IsApproved(Array.AsReadOnly(current.Participants.ToArray()), room.Confirmed.ToFrozenSet(StringComparer.Ordinal)))
            throw new InvalidOperationException("The proposed rules do not have enough confirmations.");
        install(room.Plan, true);
        _rooms.Remove(game);
    });

    private LiveRuleProposal Find(IManagedGameHost game, Guid revision) =>
        _rooms.TryGetValue(game, out var room) && room.Revision == revision ? room
            : throw new InvalidOperationException("The selected revision is no longer current.");

    private Task InGame(string id, string player, Action<IManagedGameHost, GameRuleRuntimeState> action)
    {
        if (games.Find(id) is not IManagedGameHost game)
            throw new InvalidOperationException("The selected game has no managed command queue.");
        return game.Enqueue(() =>
        {
            var current = readConfiguration();
            if (current.Rules is null || !current.Participants.Contains(player, StringComparer.Ordinal))
                throw new UnauthorizedAccessException("Only game participants may propose changes.");
            action(game, current);
        });
    }
}
