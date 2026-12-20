using Platform.Contracts;
using static Applications.Ledger.LedgerRules;

namespace Applications.Ledger;

public sealed class FundAccountOperation : NamedOperation<Book, Fund>
{
    public override string Name => "FundAccount";
    protected override bool Allows(Book book, string user, Fund input) => user == "cashier";
    protected override object Apply(Book book, CallContext call, Fund input, long version) =>
        LedgerPostings.Post(book, call, new("$" + input.Currency, input.Id, input.Currency, input.Amount), version, null, true);
}
