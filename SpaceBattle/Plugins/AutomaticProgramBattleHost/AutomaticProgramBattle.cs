using SpaceBattle.Lib;
namespace SpaceBattle.Plugins;

internal sealed class AutomaticProgramBattle(string gameId, IReadOnlyList<string> participants,
    IPlayerProgramStore store, IProgramOrderFlow programs, TimeProvider clock, TimeSpan interval,
    Action<string, Exception> report, IBattleRoundControl rounds, IHumanRoundOrders humanOrders) : IGameMechanicLifecycle
{
    private readonly PlayerIdentity[] _players = (participants ?? throw new ArgumentNullException(nameof(participants)))
        .Select(player => new PlayerIdentity(player, gameId, false)).ToArray();
    private readonly IPlayerProgramStore _store = store ?? throw new ArgumentNullException(nameof(store));
    private readonly IProgramOrderFlow _programs = programs ?? throw new ArgumentNullException(nameof(programs));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly Action<string, Exception> _report = report ?? throw new ArgumentNullException(nameof(report));
    private readonly IBattleRoundControl _rounds = rounds ?? throw new ArgumentNullException(nameof(rounds));
    private CancellationTokenSource? _active;
    private Task<ProgramOrder?[]>? _round;
    private DateTimeOffset _nextTurn;

    public void Activate()
    {
        if (_active is not null) return;
        _ = SavePrograms();
        _active = new CancellationTokenSource();
        _nextTurn = _clock.GetUtcNow();
    }

    public void Suspend()
    {
        if (_active is not { } active) return;
        _active = null;
        var round = _round;
        _round = null;
        active.Cancel();
        humanOrders.Close();
        if (round is null) active.Dispose();
        else _ = DisposeAfter(round, active);
    }

    public void Tick()
    {
        if (_active is not { } active) return;
        if (_round is { } round)
        {
            if (!round.IsCompleted) return;
            _round = null;
            humanOrders.Close();
            _nextTurn = _clock.GetUtcNow() + interval;
            if (round.IsCompletedSuccessfully) Dispatch(round.GetAwaiter().GetResult());
            else if (round.Exception is { } error) _report($"Automatic turn failed in {gameId}.", error);
            _rounds.Release();
            return;
        }
        if (_clock.GetUtcNow() < _nextTurn) return;
        var token = active.Token;
        humanOrders.Open();
        _round = Task.Run(() => Task.WhenAll(_players.Select(player => ReadOrder(player, token))), token);
    }

    public IReadOnlyDictionary<string, PlayerProgram> SavePrograms() => Bots.ToDictionary(player => player.PlayerId,
        player => _store.Find(player.PlayerId) ?? throw new InvalidOperationException("The game has no frozen player program."),
        StringComparer.Ordinal);

    public void RestorePrograms(IReadOnlyDictionary<string, PlayerProgram> saved)
    {
        if (saved.Count != Bots.Count() || Bots.Any(player =>
            !saved.TryGetValue(player.PlayerId, out var program) || program is null ||
            string.IsNullOrWhiteSpace(program.Language) || string.IsNullOrWhiteSpace(program.Source)))
            throw new FormatException("The saved programs do not match the game roster.");
        foreach (var (player, program) in saved) _store.Save(player, program);
    }

    private IEnumerable<PlayerIdentity> Bots => _players.Where(player => !humanOrders.IsHuman(player.PlayerId));

    private async Task<ProgramOrder?> ReadOrder(PlayerIdentity player, CancellationToken token)
    {
        try
        {
            return humanOrders.IsHuman(player.PlayerId)
                ? await humanOrders.Read(player.PlayerId, token).ConfigureAwait(false)
                : await _programs.ReadOrder(player, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return null; }
        catch (Exception error) when (error is PlayerProgramException or ProgramSandboxUnavailableException
            or InvalidOperationException or UnauthorizedAccessException or KeyNotFoundException)
        {
            _report($"Player {player.PlayerId} skipped an automatic turn in {gameId}.", error);
            return null;
        }
    }

    private void Dispatch(ProgramOrder?[] orders)
    {
        foreach (var (player, order) in _players.Zip(orders))
        {
            if (order is null) continue;
            try { _programs.Dispatch(player, order); }
            catch (Exception error) when (error is InvalidOperationException or UnauthorizedAccessException
                or KeyNotFoundException or FormatException)
            {
                _report($"Could not dispatch the automatic order of {player.PlayerId} in {gameId}.", error);
            }
        }
    }

    private static async Task DisposeAfter(Task round, CancellationTokenSource active)
    {
        try { await round.ConfigureAwait(false); }
        catch (Exception) when (round.IsCanceled || round.IsFaulted) { }
        finally { active.Dispose(); }
    }
}
