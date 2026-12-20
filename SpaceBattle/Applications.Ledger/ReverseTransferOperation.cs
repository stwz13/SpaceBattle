using Platform.Contracts;
using static Applications.Ledger.LedgerRules;

namespace Applications.Ledger;

public sealed class ReverseTransferOperation(ILedgerPolicy? policy = null) : NamedOperation<Book, Reverse>
{
    private readonly ILedgerPolicy _policy = policy ?? LedgerPolicy.Default;

    public override string Name => "ReverseTransfer";
    protected override bool Allows(Book book, string user, Reverse input) => _policy.Allows(user, LedgerDuty.Reverse);
    protected override object Apply(Book book, CallContext call, Reverse input, long version) =>
        LedgerPostings.ReversePair(book, call, input, version);
}
