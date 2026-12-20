using Platform.Contracts;
using static Applications.Ledger.LedgerRules;

namespace Applications.Ledger;

public sealed class OpenAccountOperation : NamedOperation<Book, Open>
{
    public override string Name => "OpenAccount";
    protected override bool Allows(Book book, string user, Open input) => user == "admin";
    protected override object Apply(Book book, CallContext call, Open input, long version)
    {
        Require(Valid(input.Id) && Valid(input.Owner) && Currency(input.Currency));
        Require(book.Accounts.TryAdd(input.Id, new(input.Currency, input.Owner)));
        return input.Id;
    }
}
