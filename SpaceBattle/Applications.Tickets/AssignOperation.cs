using Platform.Contracts;

namespace Applications.Tickets;

public sealed class AssignOperation : NamedOperation<Board, SelectTicket>
{
    public override string Name => "Assign";
    protected override bool Allows(Board board, string user, SelectTicket input) => board.TryGetValue(input.Id, out var item) && item.Assignee == null;
    protected override object Apply(Board board, CallContext call, SelectTicket input, long version) =>
        board[input.Id] = board[input.Id] with { Assignee = call.Subject };
}
