using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyFleetOrders : IGameOrderModule
{
    private readonly IReadOnlyDictionary<string, IGameContextOrder> _contextActions;

    private readonly IGameAccessRules[] _access;
    public RegisterIoCDependencyFleetOrders(IEnumerable<IGameContextOrder> contextActions) : this(contextActions, []) { }

    public RegisterIoCDependencyFleetOrders(IEnumerable<IGameContextOrder> contextActions,
        IEnumerable<IGameAccessRules> access)
    {
        _access = access.ToArray();
        ArgumentNullException.ThrowIfNull(contextActions);
        _contextActions = contextActions.ToDictionary(action => action.Action, StringComparer.Ordinal);
    }

    public void Execute()
    {
        IoCRegistrar.Register(RegisterIoCDependencyGamePlugins.ActionPolicy, _ => (Func<string, bool>)(_ => true));
        new RegisterIoCDependencyAuthorizedActions(new AuthorizationPolicy([])).Execute();
        BindInterpreter();
    }

    public void Bind(IReadOnlyList<GamePluginPackage> packages, IReadOnlyList<string> participants,
        IReadOnlySet<string> availableActions)
    {
        new RegisterIoCDependencyFleetOrders(packages.SelectMany(package => package.OrderSchemas)).BindInterpreter();
        var additions = _access.SelectMany(provider =>
            provider.Create(Ioc.Resolve<string>(GamePluginDependencies.GameId), participants));
        new RegisterIoCDependencyFleetAccess(participants, availableActions.ToArray(), additions).Execute();
    }

    private void BindInterpreter()
    {
        IoCRegistrar.Register(MessageDependencies.CommandKey(FleetOrderCommand.Name), args =>
            args is [IAuthenticatedMessage message]
                ? new FleetOrderCommand(message, new FleetOrderActionFactory(_contextActions,
                    Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage),
                    Ioc.Resolve<IAuthorizedActionFactory>(AuthorizationDependencies.Factory),
                    Ioc.Resolve<IAuthorizationPolicy>(AuthorizationDependencies.Policy),
                    Ioc.Resolve<IPlayerItemPermissions>(AuthenticationDependencies.ItemPermissions),
                    (action, context) => Ioc.Resolve<ICommand>(CommandContextDependencies.Action, action, context))
                    {
                        AllowsAction = Ioc.Resolve<Func<string, bool>>(RegisterIoCDependencyGamePlugins.ActionPolicy),
                        ValidateActor = ActorAdmission()
                    })
                : throw new UnauthorizedAccessException("A fleet order requires an authenticated player."));
    }

    private static Action<IGameItem> ActorAdmission()
    {
        ScopeExecution.TryResolve<Func<bool>>(GamePluginDependencies.OrdersEnabled.Key, out var ordersEnabled);
        ScopeExecution.TryResolve<Action<IGameItem>>(GamePluginDependencies.ActorAdmission.Key, out var validate);
        return item =>
        {
            if (ordersEnabled is not null && !ordersEnabled())
                throw new InvalidOperationException("The game no longer accepts orders.");
            validate?.Invoke(item);
        };
    }
}
