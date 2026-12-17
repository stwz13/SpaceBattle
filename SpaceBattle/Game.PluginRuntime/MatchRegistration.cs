using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Contracts;
using SpaceBattle.Lib;

namespace SpaceBattle.Modules;

internal sealed class MatchRegistration<TState, TMove, TView, TResult>(IMatchRules<TState, TMove, TView, TResult> rules)
    where TState : class where TMove : notnull where TView : class where TResult : class
{
    private static JsonSerializerOptions Format => JsonSerializerOptions.Web;

    public void Install(IGamePluginRegistration target, string section, string command)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentException.ThrowIfNullOrWhiteSpace(section);
        ArgumentException.ThrowIfNullOrWhiteSpace(command);
        var key = GamePluginService<MatchState<TState>>.Declare("Plugins.Match." + section);
        MatchState<TState> Current(IGamePluginServices scope) => scope.Resolve<MatchState<TState>>(key.Key);
        target.RegisterService(key, scope => new MatchState<TState>(
            scope.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants), rules.Create));
        target.RegisterInitialization(scope => _ = Current(scope));
        target.RegisterSnapshotSection(section, scope => Current(scope).Save(), (scope, data) => Current(scope).Restore(data));
        target.RegisterService(GameProjections.State, scope => user =>
            JsonSerializer.SerializeToNode(rules.View(Current(scope).For(user.PlayerId), user.PlayerId), Format)!.AsObject());
        target.RegisterService(GameProjections.Result, scope => user =>
            JsonSerializer.SerializeToNode(rules.Result(Current(scope).For(user.PlayerId)), Format)?.AsObject());
        target.RegisterCommand(MessageDependencies.CommandKey(command), (scope, args) =>
        {
            if (args is not [IAuthenticatedMessage message]) throw new UnauthorizedAccessException();
            return new CallbackCommand(() => scope.ExecuteAction(() =>
            {
                var state = Current(scope);
                var draft = state.For(message.PlayerId);
                if (rules.Result(draft) is not null) throw new InvalidOperationException("Match finished.");
                var move = message.Args.Deserialize<TMove>(Format) ?? throw new FormatException("Missing move.");
                rules.Apply(draft, message.PlayerId, move);
                state.Commit(draft, scope.Undo);
            }));
        });
    }
}
