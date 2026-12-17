using SpaceBattle.Contracts;

namespace SpaceBattle.Modules;

internal sealed class ScheduledMatch<T, M, V, R>(IMatchRules<T, M, V, R> rules, IStepPolicy<M> policy)
    : IMatchRules<ScheduledState<T>, M, V, R>
    where T : class where M : notnull where V : class where R : class
{
    public ScheduledState<T> Create(IReadOnlyList<string> players)
    {
        if (players.Count == 0 || players.Distinct(StringComparer.Ordinal).Count() != players.Count)
            throw new ArgumentException("Expected distinct participants.", nameof(players));
        return new(rules.Create(players), players.ToArray(), new(0, -1, []));
    }

    public void Apply(ScheduledState<T> state, string player, M move)
    {
        if (!state.Players.Contains(player)) throw new UnauthorizedAccessException();
        var next = policy.Next(state.Step, state.Players, player, move);
        rules.Apply(state.Game, player, move);
        state.Step = next;
    }

    public V View(ScheduledState<T> state, string player) => rules.View(state.Game, player);
    public R? Result(ScheduledState<T> state) => rules.Result(state.Game);
}
