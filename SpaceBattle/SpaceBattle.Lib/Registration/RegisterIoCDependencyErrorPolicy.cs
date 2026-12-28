using ICommand = Platform.Runtime.ICommand;
using System.Collections.Concurrent;
using App;
namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyErrorPolicy(
    IReadOnlyDictionary<Type, (ErrorAction Action, int Retries)> rules, ILog? log = null) : ICommand
{
    private readonly Func<IMessage, IErrorRecovery, IErrorRecovery>? _decorate;

    internal RegisterIoCDependencyErrorPolicy(IReadOnlyDictionary<Type, (ErrorAction Action, int Retries)> rules,
        ILog log, Func<IMessage, IErrorRecovery, IErrorRecovery> decorate) : this(rules, log) =>
        _decorate = decorate ?? throw new ArgumentNullException(nameof(decorate));

    public void Execute()
    {
        if (rules.Any(rule => rule.Value.Retries < 0 || !typeof(Exception).IsAssignableFrom(rule.Key)))
            throw new ArgumentException("Error rules require exception types and nonnegative retry limits.");
        var policy = new ExceptionErrorPolicy(rules.ToDictionary());
        var output = log ?? new MemoryLog(new ConcurrentQueue<(string, Exception, ErrorAction, int)>());
        var server = Ioc.Resolve<IExecutionRuntime>(ServerDependencies.Instance);
        var games = Ioc.Resolve<IManagedGameRegistry>(RuntimeServiceDependencies.Registry);
        var actions = new Dictionary<ErrorAction, IErrorAction>
        {
            [ErrorAction.Retry] = new RetryErrorAction(),
            [ErrorAction.Skip] = new SkipErrorAction(),
            [ErrorAction.StopGame] = new StopGameErrorAction(games),
            [ErrorAction.StopThread] = new StopThreadErrorAction(games, server)
        };
        IoCRegistrar.Register(ErrorDependencies.Policy, _ => policy);
        IoCRegistrar.Register(ErrorDependencies.Log, _ => output);
        IErrorRecovery CreateRecovery(string gameId) => new ErrorRecovery(gameId, policy, output, actions);
        IoCRegistrar.Register(ErrorDependencies.Recovery, args => args is [string gameId]
            ? CreateRecovery(gameId) : throw new ArgumentException("Error recovery requires a game id."));
        IErrorRecovery MessageRecovery(IMessage message)
        {
            var recovery = CreateRecovery(message.GameId);
            return _decorate is { } decorate ? decorate(message, recovery) : recovery;
        }
        Ioc.Resolve<IMessageInterpreter>(MessagePipelineDependencies.Decorate,
            (Func<IMessageInterpreter, IMessageInterpreter>)(inner => new PolicyMessageInterpreter(inner,
                (message, action) => new ErrorPolicyCommand(action, MessageRecovery(message)))));
    }
}
