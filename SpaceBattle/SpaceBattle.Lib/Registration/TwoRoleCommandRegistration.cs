using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

internal sealed class TwoRoleCommandRegistration<TTarget, TSource> : ICommand
{
    private readonly string _dependencyKey;
    private readonly string _targetRole;
    private readonly string _sourceRole;

    private readonly Func<TTarget, TSource, ICommand> _create;

    public TwoRoleCommandRegistration(string dependencyKey, string targetRole, string sourceRole,
        Func<TTarget, TSource, ICommand> create, string repeatedRoleError)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dependencyKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetRole);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceRole);
        if (targetRole == sourceRole) throw new ArgumentException(repeatedRoleError, nameof(sourceRole));
        _create = create ?? throw new ArgumentNullException(nameof(create));
        _dependencyKey = dependencyKey;
        _targetRole = targetRole;
        _sourceRole = sourceRole;
    }

    public void Execute() =>
        IoCRegistrar.Register(_dependencyKey, args => args is [ICommandContext context]
            ? _create(Adapt<TTarget>(context.GetItem(_targetRole)), Adapt<TSource>(context.GetItem(_sourceRole)))
            : throw new ArgumentException("A context command requires an ICommandContext."));

    private static T Adapt<T>(IGameItem item) => Ioc.Resolve<T>(GeneratedNames.AdapterDependency(typeof(T)), item);
}
