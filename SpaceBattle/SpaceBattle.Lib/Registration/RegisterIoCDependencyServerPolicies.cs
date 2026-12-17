namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyServerPolicies(ServerOptions options, ILog output) : ICommand
{
    private readonly Func<IMessage, IErrorRecovery, IErrorRecovery> _recovery = (_, standard) => standard;

    internal RegisterIoCDependencyServerPolicies(ServerOptions options, ILog output, Func<IMessage, IErrorRecovery, IErrorRecovery> recovery)
        : this(options, output) => _recovery = recovery ?? throw new ArgumentNullException(nameof(recovery));

    public void Execute()
    {
        new RegisterIoCDependencyPlayerAuthorization(options.Authorization.CommandTargets, options.Authorization.Players,
            options.Authorization.CommandAccessRules.ToDictionary(pair => pair.Key,
                pair => (IReadOnlyList<IAccessRule>)pair.Value.Select(name => App.Ioc.Resolve<IAccessRule>(AuthenticationDependencies.AccessRule(name))).ToArray())).Execute();
        new RegisterIoCDependencyErrorPolicy(new Dictionary<Type, (ErrorAction, int)>(), output, _recovery).Execute();
        new RegisterIoCDependencyThreadErrorHandling(output).Execute();
    }
}
