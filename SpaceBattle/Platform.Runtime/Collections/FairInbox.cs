using System.Diagnostics.CodeAnalysis;

namespace Platform.Runtime;

internal interface IApplicationWork : ICommand
{
    object Owner { get; }
}

/// <summary>One physical queue entry per admission. The next owner is chosen at execution time.</summary>
internal sealed class FairInbox(ICommandQueue inbox, int capacity) : ICommandQueue, ICommand
{
    private readonly Dictionary<object, Queue<ICommand>> _lanes = new(ReferenceEqualityComparer.Instance);
    private readonly Queue<object> _ready = new();

    public int Count => inbox.Count;
    public void CompleteAdding() => inbox.CompleteAdding();
    public void AddFirst(ICommand command) => inbox.AddFirst(command);
    public ICommand Take() => inbox.Take();
    public bool TryTake([NotNullWhen(true)] out ICommand? command) => inbox.TryTake(out command);
    public IEnumerable<ICommand> Consume() => inbox.Consume();

    public void Add(ICommand command) => Submit(command, int.MaxValue);
    public bool TryAdd(ICommand command) => Submit(command, capacity);

    private bool Submit(ICommand command, int limit)
    {
        if (command is not IApplicationWork work)
        {
            // Control commands retain their position relative to accepted work.
            inbox.Add(command);
            return true;
        }
        lock (_lanes)
        {
            var owner = work.Owner;
            var lane = _lanes.GetValueOrDefault(owner);
            if (lane?.Count >= limit) return false;
            // If adding is already closed, no command or owner is retained.
            inbox.Add(this);
            if (lane is null)
            {
                _lanes.Add(owner, lane = new Queue<ICommand>());
                _ready.Enqueue(owner);
            }
            lane.Enqueue(command);
            return true;
        }
    }

    void ICommand.Execute()
    {
        ICommand command;
        lock (_lanes)
        {
            var owner = _ready.Dequeue();
            var lane = _lanes[owner];
            command = lane.Dequeue();
            if (lane.Count == 0) _lanes.Remove(owner);
            else _ready.Enqueue(owner);
        }
        command.Execute();
    }
}
