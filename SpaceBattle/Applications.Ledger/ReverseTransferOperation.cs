using Platform.Contracts;
using static Applications.Ledger.LedgerRules;

namespace Applications.Ledger;

public sealed class ReverseTransferOperation : NamedOperation<Book, Reverse>
{
    public override string Name => "ReverseTransfer";
    protected override bool Allows(Book book, string user, Reverse input) => user == "auditor";
    protected override object Apply(Book book, CallContext call, Reverse input, long version) =>
        LedgerPostings.ReversePair(book, call, input, version);
}
