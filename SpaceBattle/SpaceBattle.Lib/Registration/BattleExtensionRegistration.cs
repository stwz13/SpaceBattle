namespace SpaceBattle.Lib;

public sealed partial class BattleExtensionRegistration
{
    private readonly List<Action<BattleOptions>> _options = [];
    private readonly List<IGameIdAdmission> _admission = [];
    private readonly List<Action<ILog>> _configure = [];
    private readonly List<Action<string>> _release = [];
    private readonly List<Func<AuthenticatedReceiverContext, IMessageReceiver, IMessageReceiver>> _receivers = [];
    private readonly List<Func<IMessage, IErrorRecovery, IErrorRecovery>> _recovery = [];
    internal NamedErrorActions NamedActions { get; private set; } = NamedErrorActions.Empty;

    internal void UseNamedErrorActions(NamedErrorActions actions)
    {
        ArgumentNullException.ThrowIfNull(actions);
        NamedActions = actions;
        if (actions.Handles(FailureSite.Order))
            _recovery.Insert(0, (message, standard) => new NamedOrderErrorRecovery(standard, actions, message.GameId));
    }

    internal RegisterIoCDependencyGameRouting? Routing { get; private set; }

    public void UseGameRouting(Func<IRouteLookup<ICommandTarget>, ILoadMeter<ICommandTarget>, IRouter<ICommandTarget>> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        Routing = new RegisterIoCDependencyGameRouting(factory);
    }

    public void AddOptions(Action<BattleOptions> configure) => _options.Add(configure ?? throw new ArgumentNullException(nameof(configure)));
    public void AddAdmission(IGameIdAdmission policy) => _admission.Add(policy ?? throw new ArgumentNullException(nameof(policy)));
    public void AfterCommands(Action<ILog> configure) => _configure.Add(configure ?? throw new ArgumentNullException(nameof(configure)));
    public void OnGameReleased(Action<string> release) => _release.Add(release ?? throw new ArgumentNullException(nameof(release)));
    public void DecorateReceiver(Func<AuthenticatedReceiverContext, IMessageReceiver, IMessageReceiver> decorate) =>
        _receivers.Add(decorate ?? throw new ArgumentNullException(nameof(decorate)));
    public void DecorateRecovery(Func<IMessage, IErrorRecovery, IErrorRecovery> decorate) =>
        _recovery.Add(decorate ?? throw new ArgumentNullException(nameof(decorate)));
    public void NotifyGameReleased(string id)
    {
        foreach (var release in _release) release(id);
    }

    internal IGameIdAdmission Admission => new GameIdAdmission(_admission.ToArray());
    internal void ApplyOptions(BattleOptions options) => _options.ForEach(configure => configure(options));
    internal void Install(ILog log) => _configure.ForEach(configure => configure(log));

    internal IMessageReceiver Receiver(AuthenticatedReceiverContext context) => _receivers.Aggregate(
        context.Create(context.Authenticate), (inner, decorate) => decorate(context, inner));

    internal IErrorRecovery Recovery(IMessage message, IErrorRecovery standard) =>
        _recovery.Aggregate(standard, (inner, decorate) => decorate(message, inner));
}
