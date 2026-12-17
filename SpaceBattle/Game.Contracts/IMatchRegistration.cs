namespace SpaceBattle.Contracts;

public interface IMatchRegistration : IGameCapability
{
    void Register<TState, TMove, TView, TResult>(string section, string command,
        IMatchRules<TState, TMove, TView, TResult> rules)
        where TState : class where TMove : notnull where TView : class where TResult : class;
}
