using Platform.Contracts;
using static Applications.Ledger.LedgerRules;

namespace Applications.Ledger;

public sealed class CloseAccountOperation : NamedOperation<Book, Account>
{
    public override string Name => "CloseAccount";
    protected override bool Allows(Book book, string user, Account input) => user == "admin";
    protected override object Apply(Book book, CallContext call, Account input, long version)
    {
        Require(book.Accounts.ContainsKey(input.Id) && !book.Accounts[input.Id].Closed && book.Balance(input.Id) == 0);
        book.Accounts[input.Id] = book.Accounts[input.Id] with { Closed = true };
        return input.Id;
    }
}
