using Platform.Contracts;

namespace Applications.Tickets;

public sealed class TicketsModule : IApplicationModule
{
    public string Id => "tickets";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration) => registration.Provide<IApplication, Tickets>(Lifetime.Process);
}

public record Ticket(string Id, string Creator, string? Assignee = null, bool Closed = false);
public record SelectTicket(string Id);
public record ListTickets();
public sealed class Board : Dictionary<string, Ticket>;
public sealed class Tickets : IApplication
{
    public Type StateType => typeof(Board);
    public object Create() => new Board();
    public void Validate(object state)
    {
        if (((Board)state).Any(p => p.Key != p.Value.Id || string.IsNullOrWhiteSpace(p.Key) ||
            string.IsNullOrWhiteSpace(p.Value.Creator) || p.Value.Closed && p.Value.Assignee == null))
            throw new Rejection(Failure.InvalidInput);
    }
    public IReadOnlyDictionary<string, IOperation> Operations { get; } = new Dictionary<string, IOperation>
    {
        ["Create"] = new Operation<Board, SelectTicket>((_, _, _) => true, (board, call, input, _) =>
        {
            if (string.IsNullOrWhiteSpace(input.Id) || !board.TryAdd(input.Id, new(input.Id, call.Subject)))
                throw new Rejection(Failure.Conflict);
            return input.Id;
        }),
        ["Assign"] = new Operation<Board, SelectTicket>((board, _, input) =>
            board.TryGetValue(input.Id, out var item) && item.Assignee == null,
            (board, call, input, _) => board[input.Id] = board[input.Id] with { Assignee = call.Subject }),
        ["Close"] = new Operation<Board, SelectTicket>((board, user, input) =>
            board.TryGetValue(input.Id, out var item) && item.Assignee == user && !item.Closed,
            (board, _, input, _) => board[input.Id] = board[input.Id] with { Closed = true }),
        ["List"] = new Operation<Board, ListTickets>((_, _, _) => true, (board, call, _, _) =>
            board.Values.Where(t => t.Assignee == null || t.Assignee == call.Subject || t.Creator == call.Subject).ToArray(), true)
    };
}
