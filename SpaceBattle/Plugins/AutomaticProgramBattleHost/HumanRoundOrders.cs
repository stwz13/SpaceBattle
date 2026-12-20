using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal interface IHumanRoundOrders
{
    bool IsHuman(string player);
    void Open();
    void Close();
    Task<ProgramOrder> Read(string player, CancellationToken token);
}

internal interface IHumanRoundInbox
{
    bool IsHuman(string player);
    Guid? GetOpenRound(string player);
    bool Submit(string player, Guid roundId, ProgramOrder order);
}

internal sealed class HumanRoundOrders(IEnumerable<string> humanPlayers) : IHumanRoundOrders, IHumanRoundInbox
{
    private readonly HashSet<string> _humans = humanPlayers.ToHashSet(StringComparer.Ordinal);
    private readonly object _gate = new();
    private Round? _round;

    public bool IsHuman(string player) => _humans.Contains(player);

    public void Open()
    {
        lock (_gate)
            _round = new Round(Guid.NewGuid(), _humans.ToDictionary(player => player,
                _ => new TaskCompletionSource<ProgramOrder>(TaskCreationOptions.RunContinuationsAsynchronously), StringComparer.Ordinal));
    }

    public void Close()
    {
        lock (_gate) _round = null;
    }

    public Guid? GetOpenRound(string player)
    {
        lock (_gate)
            return _round is { } round && round.Orders.TryGetValue(player, out var order) && !order.Task.IsCompleted ? round.Id : null;
    }

    public bool Submit(string player, Guid roundId, ProgramOrder order)
    {
        lock (_gate)
            return _round is { } round && round.Id == roundId
                && round.Orders.TryGetValue(player, out var slot) && slot.TrySetResult(order);
    }

    public Task<ProgramOrder> Read(string player, CancellationToken token)
    {
        lock (_gate)
            return _round is { } round ? round.Orders[player].Task.WaitAsync(token)
                : Task.FromCanceled<ProgramOrder>(new CancellationToken(canceled: true));
    }

    private sealed record Round(Guid Id, Dictionary<string, TaskCompletionSource<ProgramOrder>> Orders);
}
