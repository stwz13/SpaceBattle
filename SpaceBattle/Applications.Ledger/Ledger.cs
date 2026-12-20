using Platform.Contracts;
using static Applications.Ledger.LedgerRules;

namespace Applications.Ledger;

public sealed class LedgerModule : IApplicationModule
{
    public string Id => "ledger";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration)
    {
        registration.Provide<IApplication, Ledger>(Lifetime.Process);
        registration.Provide<INamedOperation, OpenAccountOperation>(Lifetime.Process, multiple: true);
        registration.Provide<INamedOperation, CloseAccountOperation>(Lifetime.Process, multiple: true);
        registration.Provide<INamedOperation, FundAccountOperation>(Lifetime.Process, multiple: true);
        registration.Provide<INamedOperation, TransferOperation>(Lifetime.Process, multiple: true);
        registration.Provide<INamedOperation, ReverseTransferOperation>(Lifetime.Process, multiple: true);
        registration.Provide<INamedOperation, GetBalanceOperation>(Lifetime.Process, multiple: true);
        registration.Provide<INamedOperation, StatementOperation>(Lifetime.Process, multiple: true);
    }
}

public record Open(string Id, string Currency, string Owner);
public record Account(string Id);
public record Fund(string Id, string Currency, long Amount);
public record Transfer(string From, string To, string Currency, long Amount);
public record Reverse(Guid Original);
public record Entry(Guid Operation, long Version, string Account, long Amount, Guid? Original);
public record AccountInfo(string Currency, string Owner, bool Closed = false);
public sealed class Book
{
    public Dictionary<string, AccountInfo> Accounts { get; init; } = [];
    public List<Entry> Journal { get; init; } = [];
    public long Balance(string id) => Journal.Where(e => e.Account == id).Sum(e => e.Amount);
    public bool CanRead(string id, string user) => Accounts.TryGetValue(id, out var account) && account.Owner == user;
}

public sealed class Ledger(INamedOperation[] operations, ILedgerPolicy? policy = null) : ISectionedApplication
{
    private readonly ILedgerPolicy _policy = policy ?? LedgerPolicy.Default;

    public IReadOnlyList<StateSection> Sections { get; } = [
        new("ledger", "accounts", 1, true, typeof(Dictionary<string, AccountInfo>),
            state => ((Book)state).Accounts, (state, data) =>
            {
                foreach (var account in (Dictionary<string, AccountInfo>)data)
                    ((Book)state).Accounts.Add(account.Key, account.Value);
            }),
        new("ledger", "postings", 1, true, typeof(List<Entry>),
            state => ((Book)state).Journal, (state, data) => ((Book)state).Journal.AddRange((List<Entry>)data))
    ];

    public Type StateType => typeof(Book);
    public object Create() => new Book();
    public IReadOnlyDictionary<string, IOperation> Operations { get; } =
        (operations ?? throw new ArgumentNullException(nameof(operations))).ToDictionary(operation => operation.Name,
            operation => (IOperation)operation, StringComparer.Ordinal);

    public void Validate(object state)
    {
        var book = (Book)state;
        Require(book.Accounts.All(a => Valid(a.Key) && Valid(a.Value.Owner) && _policy.Supports(a.Value.Currency)));
        var replay = new Book { Accounts = book.Accounts.ToDictionary(p => p.Key, p => p.Value with { Closed = false }) };
        long previous = 0;
        var ids = new HashSet<Guid>();
        foreach (var pair in book.Journal.Chunk(2))
        {
            var debit = pair[0];
            Require(pair.Length == 2 && debit.Version > previous && ids.Add(debit.Operation) && book.Accounts.ContainsKey(pair[1].Account));
            var call = new CallContext("ledger", "verify", debit.Operation, "verify");
            var currency = book.Accounts[pair[1].Account].Currency;
            if (debit.Original is Guid original) LedgerPostings.ReversePair(replay, call, new(original), debit.Version);
            else LedgerPostings.Post(replay, call, new(debit.Account, pair[1].Account, currency, pair[1].Amount), debit.Version, null, debit.Account == "$" + currency);
            previous = debit.Version;
        }
        Require(replay.Journal.SequenceEqual(book.Journal) && book.Accounts.All(p => !p.Value.Closed || book.Balance(p.Key) == 0));
    }
}
