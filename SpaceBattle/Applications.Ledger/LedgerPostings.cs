using Platform.Contracts;
using static Applications.Ledger.LedgerRules;

namespace Applications.Ledger;

internal static class LedgerPostings
{
    internal static object ReversePair(Book book, CallContext call, Reverse input, long version)
    {
        var pair = book.Journal.Where(e => e.Operation == input.Original).ToArray();
        Require(pair.Length == 2 && pair[0].Original == null && !pair[0].Account.StartsWith('$') &&
            !book.Journal.Any(e => e.Original == input.Original));
        var currency = book.Accounts[pair[1].Account].Currency;
        return Post(book, call, new(pair[1].Account, pair[0].Account, currency, pair[1].Amount), version, input.Original, false);
    }

    internal static object Post(Book book, CallContext call, Transfer input, long version, Guid? original, bool funding)
    {
        Require(input.Amount > 0 && input.From != input.To && book.Accounts.TryGetValue(input.To, out var credit) &&
            !credit.Closed && credit.Currency == input.Currency);
        if (!funding)
            Require(book.Accounts.TryGetValue(input.From, out var debit) && !debit.Closed &&
                debit.Currency == input.Currency && book.Balance(input.From) >= input.Amount);
        _ = checked(book.Balance(input.From) - input.Amount);
        book.Journal.Add(new(call.OperationId, version, input.From, -input.Amount, original));
        _ = checked(book.Balance(input.To) + input.Amount);
        book.Journal.Add(new(call.OperationId, version, input.To, input.Amount, original));
        return call.OperationId;
    }
}
