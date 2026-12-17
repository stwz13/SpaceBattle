namespace SpaceBattle.Contracts;

/// <summary>Rules operate on an isolated state copy. Return null until the game has a result.</summary>
public interface IMatchRules<TState, in TMove, out TView, out TResult>
    where TState : class where TMove : notnull where TView : class where TResult : class
{
    TState Create(IReadOnlyList<string> players);
    void Apply(TState state, string player, TMove move);
    TView View(TState state, string player);
    TResult? Result(TState state);
}
