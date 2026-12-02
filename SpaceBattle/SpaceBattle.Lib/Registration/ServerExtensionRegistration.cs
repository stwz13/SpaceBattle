namespace SpaceBattle.Lib;

public sealed partial class ServerExtensionRegistration
{
    private readonly List<Action<ServerOptions>> _options = [];
    private readonly List<IGameIdAdmission> _admission = [];
    private readonly List<Action<ILog>> _configure = [];
    private readonly List<Action<string>> _release = [];
    private readonly List<Func<AuthenticatedReceiverContext, IMessageReceiver, IMessageReceiver>> _receivers = [];
    private readonly List<Func<IMessage, IErrorRecovery, IErrorRecovery>> _recovery = [];
    private IBattleExecutionPolicy _battleExecution = new StandardBattleExecution();
    internal NamedErrorActions NamedActions { get; private set; } = NamedErrorActions.Empty;

    internal void UseNamedErrorActions(NamedErrorActions actions)
    {
        NamedActions = actions ?? throw new ArgumentNullException(nameof(actions));
        if (actions.Handles(FailureSite.Order))
            _recovery.Insert(0, (message, standard) => new NamedOrderErrorRecovery(standard, actions, message.GameId));
    }

    public void AddOptions(Action<ServerOptions> configure) => _options.Add(configure ?? throw new ArgumentNullException(nameof(configure)));
    public void AddAdmission(IGameIdAdmission policy) => _admission.Add(policy ?? throw new ArgumentNullException(nameof(policy)));
    public void AfterCommands(Action<ILog> configure) => _configure.Add(configure ?? throw new ArgumentNullException(nameof(configure)));
    public void OnGameReleased(Action<string> release) => _release.Add(release ?? throw new ArgumentNullException(nameof(release)));
    public void DecorateReceiver(Func<AuthenticatedReceiverContext, IMessageReceiver, IMessageReceiver> decorate) =>
        _receivers.Add(decorate ?? throw new ArgumentNullException(nameof(decorate)));
    public void DecorateRecovery(Func<IMessage, IErrorRecovery, IErrorRecovery> decorate) =>
        _recovery.Add(decorate ?? throw new ArgumentNullException(nameof(decorate)));
    public void UseBattleExecution(IBattleExecutionPolicy policy) => _battleExecution = policy ?? throw new ArgumentNullException(nameof(policy));

    public void DecorateBattleExecution(Func<IBattleExecutionPolicy, IBattleExecutionPolicy> decorate)
    {
        ArgumentNullException.ThrowIfNull(decorate);
        _battleExecution = decorate(_battleExecution);
    }

    public void NotifyGameReleased(string id)
    {
        foreach (var release in _release) release(id);
    }

    internal IGameIdAdmission Admission => new GameIdAdmission(_admission.ToArray());
    internal IBattleExecutionPolicy BattlePolicy => _battleExecution;
    internal void ApplyOptions(ServerOptions options) => _options.ForEach(configure => configure(options));
    internal void Install(ILog log) => _configure.ForEach(configure => configure(log));

    internal IMessageReceiver Receiver(AuthenticatedReceiverContext context) => _receivers.Aggregate(
        context.Create(context.Authenticate), (inner, decorate) => decorate(context, inner));

    internal IErrorRecovery Recovery(IMessage message, IErrorRecovery standard) =>
        _recovery.Aggregate(standard, (inner, decorate) => decorate(message, inner));
}
