using SpaceBattle.Contracts;
using SpaceBattle.Lib;

namespace SpaceBattle.Modules;

internal sealed class GameModuleBuilder(IGamePluginRegistration registration) : IGameModuleBuilder, IMatchRegistration
{
    public void Register<TState, TMove, TView, TResult>(string section, string command,
        IMatchRules<TState, TMove, TView, TResult> rules)
        where TState : class where TMove : notnull where TView : class where TResult : class =>
        new MatchRegistration<TState, TMove, TView, TResult>(rules).Install(registration, section, command);

    private readonly HashSet<string> _ownedKinds = new(StringComparer.Ordinal);

    public void OwnedItem(string kind, string id, Func<IReadOnlyList<string>, string> owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (_ownedKinds.Add(kind))
            registration.RegisterItemKind(new GamePluginItemKind(kind, ["Owner"], serverManaged: true));
        registration.RegisterInitialization(services =>
        {
            var participants = services.Resolve<IReadOnlyList<string>>(GamePluginDependencies.Participants);
            var player = owner(participants);
            if (!participants.Contains(player, StringComparer.Ordinal)) throw new UnauthorizedAccessException();
            services.Resolve<IItemCreator>(ItemDependencies.Creator).Create(kind, id, [new("Owner", player)]);
        });
    }

    public IGameStateBuilder<T> State<T>(string name, Func<T> create) where T : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(create);
        var key = GamePluginService<T>.Declare("Plugins." + name);
        registration.RegisterService(key, _ => create());
        return new GameStateBuilder<T>(registration, registration, registration, key);
    }
}
