using Platform.Contracts;

namespace Applications.Tickets;

public sealed class ListOperation : NamedOperation<Board, ListTickets>
{
    public override string Name => "List";
    public override bool Query => true;
    protected override bool Allows(Board board, string user, ListTickets input) => true;
    protected override object Apply(Board board, CallContext call, ListTickets input, long version) =>
        board.Values.Where(t => t.Assignee == null || t.Assignee == call.Subject || t.Creator == call.Subject).ToArray();
}
