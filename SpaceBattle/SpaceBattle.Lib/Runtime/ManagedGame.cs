namespace SpaceBattle.Lib;

public sealed class ManagedGame(IGame inner, IGameScope scope, IGameExecutionState state) : IManagedGame
{
    private readonly IGame _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IGameExecutionState _state = state ?? throw new ArgumentNullException(nameof(state));

    public IGameScope Scope { get; } = scope ?? throw new ArgumentNullException(nameof(scope));
    public GameMeasurements? Measurements => (_inner as Game)?.Measurements;
    public bool Paused { get => _state.Paused; set => _state.Paused = value; }
    public string Id => _inner.Id;
    public bool HasCommands => !Paused && _inner.HasCommands;
    public IReadOnlyCollection<ICommand> Pending => _inner.Pending;
    public void Post(ICommand command) => _inner.Post(command);
    public void Execute() { if (!Paused) _inner.Execute(); }
}
