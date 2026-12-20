using Platform.Contracts;

namespace Applications.Tickets;

public sealed class CloseOperation : NamedOperation<Board, SelectTicket>
{
    public override string Name => "Close";
    protected override bool Allows(Board board, string user, SelectTicket input) => board.TryGetValue(input.Id, out var item) && item.Assignee == user && !item.Closed;
    protected override object Apply(Board board, CallContext call, SelectTicket input, long version) =>
        board[input.Id] = board[input.Id] with { Closed = true };
}
