using System.Runtime.CompilerServices;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class LiveRuleChanges(IGameRegistry games, Func<GameActionRules, GameRulePlan> prepare,
    IGameRuleValidation validation, Func<GameRuleRuntimeState> readConfiguration, Action<GameRulePlan, bool> install)
{
    private sealed class Room(Guid revision, GameRulePlan plan)
    {
        public Guid Revision { get; } = revision;
        public GameRulePlan Plan { get; } = plan;
        public HashSet<string> Confirmed { get; } = new(StringComparer.Ordinal);
    }

    private readonly ConditionalWeakTable<IManagedGameHost, Room> _rooms = new();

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
            _rooms.Add(game, new Room(revision, plan));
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
        if (!current.Participants.All(room.Confirmed.Contains))
            throw new InvalidOperationException("All participants must confirm the proposed rules.");
        install(room.Plan, true);
        _rooms.Remove(game);
    });

    private Room Find(IManagedGameHost game, Guid revision) =>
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
