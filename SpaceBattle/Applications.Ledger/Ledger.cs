using Platform.Contracts;

namespace Applications.Ledger;

public sealed class LedgerModule : IApplicationModule
{
    public string Id => "ledger";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration) => registration.Provide<IApplication, Ledger>(Lifetime.Process);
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

public sealed class Ledger : ISectionedApplication
{
    private readonly ILedgerPolicy _policy;

    public Ledger(ILedgerPolicy? policy = null)
    {
        _policy = policy ?? new LedgerPolicy();
        Operations = BuildOperations();
    }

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
    private static bool Valid(string value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 64 && !value.StartsWith('$');
    private static void Require(bool condition)
    {
        if (!condition) throw new Rejection(Failure.InvalidInput);
    }

    public IReadOnlyDictionary<string, IOperation> Operations { get; }

    private IReadOnlyDictionary<string, IOperation> BuildOperations() => new Dictionary<string, IOperation>
    {
        ["OpenAccount"] = new Operation<Book, Open>((_, user, _) => _policy.Allows(user, LedgerDuty.ManageAccounts), (book, _, input, _) =>
        {
            Require(Valid(input.Id) && Valid(input.Owner) && _policy.Supports(input.Currency));
            Require(book.Accounts.TryAdd(input.Id, new(input.Currency, input.Owner)));
            return input.Id;
        }),
        ["CloseAccount"] = new Operation<Book, Account>((_, user, _) => _policy.Allows(user, LedgerDuty.ManageAccounts), (book, _, input, _) =>
        {
            Require(book.Accounts.ContainsKey(input.Id) && !book.Accounts[input.Id].Closed && book.Balance(input.Id) == 0);
            book.Accounts[input.Id] = book.Accounts[input.Id] with { Closed = true };
            return input.Id;
        }),
        ["FundAccount"] = new Operation<Book, Fund>((_, user, _) => _policy.Allows(user, LedgerDuty.Fund), (book, call, input, version) =>
            Post(book, call, new("$" + input.Currency, input.Id, input.Currency, input.Amount), version, null, true)),
        ["Transfer"] = new Operation<Book, Transfer>((book, user, input) => book.CanRead(input.From, user),
            (book, call, input, version) => Post(book, call, input, version, null, false)),
        ["ReverseTransfer"] = new Operation<Book, Reverse>((_, user, _) => _policy.Allows(user, LedgerDuty.Reverse), ReversePair),
        ["GetBalance"] = new Operation<Book, Account>((book, user, input) => book.CanRead(input.Id, user),
            (book, _, input, _) => book.Balance(input.Id), true),
        ["Statement"] = new Operation<Book, Account>((book, user, input) => book.CanRead(input.Id, user),
            (book, _, input, _) => book.Journal.Where(e => e.Account == input.Id).ToArray(), true)
    };

    private static object ReversePair(Book book, CallContext call, Reverse input, long version)
    {
        var pair = book.Journal.Where(e => e.Operation == input.Original).ToArray();
        Require(pair.Length == 2 && pair[0].Original == null && !pair[0].Account.StartsWith('$') &&
            !book.Journal.Any(e => e.Original == input.Original));
        var currency = book.Accounts[pair[1].Account].Currency;
        return Post(book, call, new(pair[1].Account, pair[0].Account, currency, pair[1].Amount), version, input.Original, false);
    }

    private static object Post(Book book, CallContext call, Transfer input, long version, Guid? original, bool funding)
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
            if (debit.Original is Guid original) ReversePair(replay, call, new(original), debit.Version);
            else Post(replay, call, new(debit.Account, pair[1].Account, currency, pair[1].Amount), debit.Version, null, debit.Account == "$" + currency);
            previous = debit.Version;
        }
        Require(replay.Journal.SequenceEqual(book.Journal) && book.Accounts.All(p => !p.Value.Closed || book.Balance(p.Key) == 0));
    }
}
