namespace SpaceBattle.Lib;

public class GameQueue : IGameQueue
{
    private readonly Queue<ICommand> _commands = new();

    public const int DefaultCapacity = 4096;
    public int Capacity { get; }

    public GameQueue() : this(Environment.GetEnvironmentVariable("SPACEBATTLE_GAME_QUEUE_CAPACITY")) { }

    public GameQueue(string? setting) : this(int.Parse(setting
        ?? DefaultCapacity.ToString(System.Globalization.CultureInfo.InvariantCulture),
        System.Globalization.CultureInfo.InvariantCulture)) { }

    public GameQueue(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        Capacity = capacity;
    }

    public virtual IGameQueue CreateAdmissionQueue() => new ReservableGameQueue(this);

    public bool HasCommands => _commands.Count > 0;

    public IReadOnlyCollection<ICommand> Pending => Array.AsReadOnly(_commands.ToArray());

    public void Enqueue(ICommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (_commands.Count >= Capacity) throw new ServerOverloadedException("The game queue is full.");
        _commands.Enqueue(command);
    }

    public ICommand Dequeue() => _commands.Dequeue();
}
