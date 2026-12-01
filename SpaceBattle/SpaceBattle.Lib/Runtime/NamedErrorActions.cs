namespace SpaceBattle.Lib;

public sealed class NamedErrorActions
{
    internal static NamedErrorActions Empty { get; } = new([], []);
    private readonly IReadOnlyDictionary<(FailureSite Site, string Error), INamedErrorAction> _rules;
    private readonly HashSet<FailureSite> _sites;

    public NamedErrorActions(IEnumerable<NamedErrorRule> rules, IEnumerable<INamedErrorAction> handlers)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(handlers);
        var actions = handlers.ToDictionary(handler => ValidName(handler.Name), StringComparer.Ordinal);
        var selected = new Dictionary<(FailureSite, string), INamedErrorAction>();
        foreach (var rule in rules)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(rule.ExceptionType);
            if (!Enum.IsDefined(rule.Site)) throw new ArgumentOutOfRangeException(nameof(rules), rule.Site, "Unknown failure site.");
            if (!actions.TryGetValue(ValidName(rule.Action), out var action))
                throw new ArgumentException($"Unknown error action '{rule.Action}'.", nameof(rules));
            selected.Add((rule.Site, rule.ExceptionType), action);
        }
        _rules = selected;
        _sites = selected.Keys.Select(key => key.Item1).ToHashSet();
    }

    public bool Handles(FailureSite site) => _sites.Contains(site);

    public void Execute(string gameId, FailureSite site, Action execute, Action? onHandled = null)
    {
        try { execute(); }
        catch (Exception error)
        {
            if (!_rules.TryGetValue((site, error.GetType().FullName!), out var action) ||
                !action.Handle(new NamedErrorContext(gameId, site, error))) throw;
            onHandled?.Invoke();
        }
    }

    internal ICommandReceiver Protect(ICommandReceiver receiver, string gameId, FailureSite site, Action? onHandled = null) =>
        Handles(site) ? new CommandReceiver(command => receiver.Receive(
            new CallbackCommand(() => Execute(gameId, site, command.Execute, onHandled)))) : receiver;

    private static string ValidName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return name;
    }
}
