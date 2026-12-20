using Platform.Contracts;
using static Applications.Ledger.LedgerRules;

namespace Applications.Ledger;

public sealed class OpenAccountOperation(ILedgerPolicy? policy = null) : NamedOperation<Book, Open>
{
    private readonly ILedgerPolicy _policy = policy ?? LedgerPolicy.Default;

    public override string Name => "OpenAccount";
    protected override bool Allows(Book book, string user, Open input) => _policy.Allows(user, LedgerDuty.ManageAccounts);
    protected override object Apply(Book book, CallContext call, Open input, long version)
    {
        Require(Valid(input.Id) && Valid(input.Owner) && _policy.Supports(input.Currency));
        Require(book.Accounts.TryAdd(input.Id, new(input.Currency, input.Owner)));
        return input.Id;
    }
}
