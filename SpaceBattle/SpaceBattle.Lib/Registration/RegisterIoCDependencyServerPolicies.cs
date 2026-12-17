namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyServerPolicies(AuthorizationOptions authorization, ILog output) : ICommand
{
    public RegisterIoCDependencyServerPolicies(ServerOptions options, ILog output)
        : this(options.Authorization, output) { }

    private readonly Func<IMessage, IErrorRecovery, IErrorRecovery> _recovery = (_, standard) => standard;

    internal RegisterIoCDependencyServerPolicies(AuthorizationOptions authorization, ILog output, Func<IMessage, IErrorRecovery, IErrorRecovery> recovery)
        : this(authorization, output) => _recovery = recovery ?? throw new ArgumentNullException(nameof(recovery));

    public void Execute()
    {
        new RegisterIoCDependencyPlayerAuthorization(authorization.CommandTargets, authorization.Players,
            authorization.CommandAccessRules.ToDictionary(pair => pair.Key,
                pair => (IReadOnlyList<IAccessRule>)pair.Value.Select(name => App.Ioc.Resolve<IAccessRule>(AuthenticationDependencies.AccessRule(name))).ToArray())).Execute();
        new RegisterIoCDependencyErrorPolicy(new Dictionary<Type, (ErrorAction, int)>(), output, _recovery).Execute();
        new RegisterIoCDependencyThreadErrorHandling(output).Execute();
    }
}
