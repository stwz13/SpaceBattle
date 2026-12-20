using Platform.Contracts;
using static Applications.Ledger.LedgerRules;

namespace Applications.Ledger;

public sealed class FundAccountOperation(ILedgerPolicy? policy = null) : NamedOperation<Book, Fund>
{
    private readonly ILedgerPolicy _policy = policy ?? LedgerPolicy.Default;

    public override string Name => "FundAccount";
    protected override bool Allows(Book book, string user, Fund input) => _policy.Allows(user, LedgerDuty.Fund);
    protected override object Apply(Book book, CallContext call, Fund input, long version) =>
        LedgerPostings.Post(book, call, new("$" + input.Currency, input.Id, input.Currency, input.Amount), version, null, true);
}
