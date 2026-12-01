using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

public sealed partial class OrderReceiptBook : IOrderReceiptBook
{
    private readonly int _capacity;
    private readonly TimeSpan _retention;
    private readonly TimeProvider _clock;
    private readonly Dictionary<Guid, Entry> _receipts = new();
    private readonly object _gate = new();

    public OrderReceiptBook(int capacity, TimeSpan retention, TimeProvider clock)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        if (retention <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(retention));
        _capacity = capacity;
        _retention = retention;
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public Guid Begin(PlayerIdentity player)
    {
        ArgumentNullException.ThrowIfNull(player);
        lock (_gate)
        {
            if (_receipts.Count >= _capacity)
                MakeRoom();
            var id = Guid.NewGuid();
            _receipts.Add(id, new Entry(player.GameId, player.PlayerId, new OrderReceipt(id, OrderExecutionStatus.Queued), _clock.GetTimestamp()));
            return id;
        }
    }

    public void Abandon(Guid id)
    {
        lock (_gate) _receipts.Remove(id);
    }

    public OrderReceipt? Find(PlayerIdentity player, Guid id)
    {
        ArgumentNullException.ThrowIfNull(player);
        lock (_gate)
        {
            if (!_receipts.TryGetValue(id, out var entry) || entry.PlayerId != player.PlayerId || entry.GameId != player.GameId)
                return null;
            if (!IsExpired(entry)) return entry.Receipt;
            _receipts.Remove(id);
            return null;
        }
    }

    public void Complete(Guid id, Exception? error)
    {
        lock (_gate)
        {
            if (!_receipts.TryGetValue(id, out var entry) || entry.Receipt.Status is not (OrderExecutionStatus.Queued or OrderExecutionStatus.Running)) return;
            var (status, reason) = error switch
            {
                null => (OrderExecutionStatus.Executed, (string?)null),
                UnauthorizedAccessException => (OrderExecutionStatus.Rejected, "forbidden"),
                MessageFormatException => (OrderExecutionStatus.Rejected, "invalid_order"),
                KeyNotFoundException => (OrderExecutionStatus.Rejected, "resource_not_found"),
                BattleFinishedException => (OrderExecutionStatus.Rejected, "battle_finished"),
                InvalidOperationException => (OrderExecutionStatus.Failed, "operation_failed"),
                _ => (OrderExecutionStatus.Failed, "execution_failed"),
            };
            _receipts[id] = entry with { Receipt = new OrderReceipt(id, status, reason) };
        }
    }

    public void Start(Guid id)
    {
        lock (_gate)
            if (_receipts.TryGetValue(id, out var entry) && entry.Receipt.Status == OrderExecutionStatus.Queued)
                _receipts[id] = entry with { Receipt = entry.Receipt with { Status = OrderExecutionStatus.Running } };
    }

    public void CloseGame(string gameId)
    {
        lock (_gate)
            foreach (var entry in _receipts.Values.Where(entry => entry.GameId == gameId && entry.Receipt.Status == OrderExecutionStatus.Queued).ToArray())
            {
                var id = entry.Receipt.OrderId;
                _receipts[id] = entry with { Receipt = new OrderReceipt(id, OrderExecutionStatus.Rejected, "battle_finished") };
            }
    }

    private bool IsExpired(Entry entry) => _clock.GetElapsedTime(entry.CreatedAt) >= _retention;

    private void MakeRoom()
    {
        foreach (var pair in _receipts.Where(pair => IsExpired(pair.Value)).ToArray()) _receipts.Remove(pair.Key);
        if (_receipts.Count < _capacity) return;
        var oldest = _receipts.Values.Where(entry => entry.Receipt.Status is not (OrderExecutionStatus.Queued or OrderExecutionStatus.Running))
            .MinBy(entry => entry.CreatedAt) ?? throw new ServerOverloadedException("The order receipt store is full.");
        _receipts.Remove(oldest.Receipt.OrderId);
    }
}
