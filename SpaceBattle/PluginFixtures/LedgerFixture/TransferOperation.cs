using Platform.Contracts;
using static LedgerFixture.LedgerRules;

namespace LedgerFixture;

public sealed class TransferOperation : NamedOperation<Book, Transfer>
{
    public override string Name => "Transfer";
    protected override bool Allows(Book book, string user, Transfer input) => book.CanRead(input.From, user);
    protected override object Apply(Book book, CallContext call, Transfer input, long version) =>
        LedgerPostings.Post(book, call, input, version, null, false);
}
