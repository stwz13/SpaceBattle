using SpaceBattle.Contracts;

namespace SpaceBattle.Modules;

public sealed class MatchSchedules : IMatchSchedules
{
    public IStepPolicy<object> Turns { get; } = new TurnPolicy();
    public IStepPolicy<object> Rounds { get; } = new RoundPolicy();
    public IStepPolicy<M> Events<M>(Func<M, long> time, Func<M, long> sequence) => new EventPolicy<M>(time, sequence);

    public IMatchRules<ScheduledState<T>, M, V, R> Schedule<T, M, V, R>(
        IMatchRules<T, M, V, R> rules, IStepPolicy<M> policy)
        where T : class where M : notnull where V : class where R : class =>
        new ScheduledMatch<T, M, V, R>(rules, policy);
}
