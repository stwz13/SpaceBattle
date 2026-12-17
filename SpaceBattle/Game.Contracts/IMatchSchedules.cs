namespace SpaceBattle.Contracts;

/// <summary>Wraps the move handler with a per-game, snapshot-aware logical clock.</summary>
public interface IMatchSchedules : IGameCapability
{
    IMatchRules<ScheduledState<T>, M, V, R> Schedule<T, M, V, R>(
        IMatchRules<T, M, V, R> rules, IStepPolicy<M> policy)
        where T : class where M : notnull where V : class where R : class;

    IStepPolicy<object> Turns { get; }
    IStepPolicy<object> Rounds { get; }
    IStepPolicy<M> Events<M>(Func<M, long> time, Func<M, long> sequence);
}
