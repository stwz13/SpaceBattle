using Platform.Contracts;

namespace Applications.Tickets;

public sealed class CreateOperation : NamedOperation<Board, SelectTicket>
{
    public override string Name => "Create";
    protected override bool Allows(Board board, string user, SelectTicket input) => true;
    protected override object Apply(Board board, CallContext call, SelectTicket input, long version)
    {
        if (string.IsNullOrWhiteSpace(input.Id) || !board.TryAdd(input.Id, new(input.Id, call.Subject)))
            throw new Rejection(Failure.Conflict);
        return input.Id;
    }
}
