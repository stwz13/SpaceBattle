namespace SpaceBattle.Lib;

/// <summary>Only the worker touches the FIFO. Producers share the slot counter.</summary>
public sealed class ReservableGameQueue : IGameQueue, IGameAdmission
{
    private readonly GameQueue _queue;
    private readonly SemaphoreSlim _slots;

    public ReservableGameQueue(GameQueue queue)
    {
        ArgumentNullException.ThrowIfNull(queue);
        _queue = queue;
        _slots = new SemaphoreSlim(queue.Capacity - queue.Pending.Count, queue.Capacity);
    }

    public bool HasCommands => _queue.HasCommands;
    public IGameAdmission Admission => this;
    public int Available => _slots.CurrentCount;
    public IReadOnlyCollection<ICommand> Pending => _queue.Pending;

    private void Reserve()
    {
        if (!_slots.Wait(0)) throw new ServerOverloadedException("The game queue is full.");
    }

    public void Enqueue(ICommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        Reserve();
        _queue.Enqueue(command);
    }

    public ICommand Dequeue()
    {
        var command = _queue.Dequeue();
        _slots.Release();
        return command;
    }

    public void Submit(IGameRunner owner, Func<IGameRunner, bool> submit)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(submit);
        Reserve();
        var ticket = new ReservedPost(this, owner);
        try
        {
            if (!submit(ticket)) throw new ServerOverloadedException("The game thread is full.");
        }
        catch
        {
            ticket.Cancel();
            throw;
        }
    }

    private sealed class ReservedPost(ReservableGameQueue queue, IGameRunner owner) : IGameRunner
    {
        private int _claimed;
        public void Execute() => owner.Execute();
        public void Wake() => owner.Wake();

        public void Post(ICommand command)
        {
            ArgumentNullException.ThrowIfNull(command);
            if (Interlocked.Exchange(ref _claimed, 1) != 0) throw new InvalidOperationException("Reservation already used.");
            queue._queue.Enqueue(command);
            owner.Wake();
        }

        public void Cancel()
        {
            if (Interlocked.Exchange(ref _claimed, 1) == 0) queue._slots.Release();
        }
    }
}
