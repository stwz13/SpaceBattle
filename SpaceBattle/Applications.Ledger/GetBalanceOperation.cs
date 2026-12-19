using Platform.Contracts;
using static Applications.Ledger.LedgerRules;

namespace Applications.Ledger;

public sealed class GetBalanceOperation : NamedOperation<Book, Account>
{
    public override string Name => "GetBalance";
    public override bool Query => true;
    protected override bool Allows(Book book, string user, Account input) => book.CanRead(input.Id, user);
    protected override object Apply(Book book, CallContext call, Account input, long version) =>
        book.Balance(input.Id);
}
