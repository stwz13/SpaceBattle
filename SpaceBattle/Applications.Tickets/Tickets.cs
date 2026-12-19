using Platform.Contracts;

namespace Applications.Tickets;

public sealed class TicketsModule : IApplicationModule
{
    public string Id => "tickets";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration)
    {
        registration.Provide<IApplication, Tickets>(Lifetime.Process);
        registration.Provide<INamedOperation, CreateOperation>(Lifetime.Process, multiple: true);
        registration.Provide<INamedOperation, AssignOperation>(Lifetime.Process, multiple: true);
        registration.Provide<INamedOperation, CloseOperation>(Lifetime.Process, multiple: true);
        registration.Provide<INamedOperation, ListOperation>(Lifetime.Process, multiple: true);
    }
}

public record Ticket(string Id, string Creator, string? Assignee = null, bool Closed = false);
public record SelectTicket(string Id);
public record ListTickets();
public sealed class Board : Dictionary<string, Ticket>;
public sealed class Tickets(INamedOperation[] operations) : IApplication
{
    public Type StateType => typeof(Board);
    public object Create() => new Board();
    public void Validate(object state)
    {
        if (((Board)state).Any(p => p.Key != p.Value.Id || string.IsNullOrWhiteSpace(p.Key) ||
            string.IsNullOrWhiteSpace(p.Value.Creator) || p.Value.Closed && p.Value.Assignee == null))
            throw new Rejection(Failure.InvalidInput);
    }
    public IReadOnlyDictionary<string, IOperation> Operations { get; } =
        (operations ?? throw new ArgumentNullException(nameof(operations))).ToDictionary(operation => operation.Name,
            operation => (IOperation)operation, StringComparer.Ordinal);
}
