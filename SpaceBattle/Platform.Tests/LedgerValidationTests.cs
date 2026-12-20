using Adapters.Execution;
using Applications.Ledger;
using Platform.Contracts;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    [Fact]
    public async Task Rejected_ledger_commands_leave_balances_and_postings_intact()
    {
        await using var api = Start(new MemoryStore());
        await Seed(api);
        var original = api.Export("operator");
        var funding = original.Entries[2].Request.Id;
        var invalid = new (string Subject, Request Request, Failure Reason)[]
        {
            ("alice", Cmd("OpenAccount", new Open("C", "RUB", "alice")), Failure.Forbidden),
            ("admin", Cmd("OpenAccount", new Open("A", "RUB", "alice")), Failure.InvalidInput),
            ("admin", Cmd("OpenAccount", new Open(new string('x', 65), "RUB", "alice")), Failure.InvalidInput),
            ("admin", Cmd("OpenAccount", new Open("$RUB", "RUB", "alice")), Failure.InvalidInput),
            ("admin", Cmd("OpenAccount", new Open("C", "RUB", " ")), Failure.InvalidInput),
            ("admin", Cmd("OpenAccount", new Open("C", "GBP", "alice")), Failure.InvalidInput),
            ("admin", Cmd("CloseAccount", new Account("missing")), Failure.InvalidInput),
            ("admin", Cmd("CloseAccount", new Account("A")), Failure.InvalidInput),
            ("cashier", Cmd("FundAccount", new Fund("missing", "RUB", 1)), Failure.InvalidInput),
            ("alice", Cmd("Transfer", new Transfer("A", "missing", "RUB", 1)), Failure.InvalidInput),
            ("alice", Cmd("Transfer", new Transfer("missing", "B", "RUB", 1)), Failure.Forbidden),
            ("auditor", Cmd("ReverseTransfer", new Reverse(Guid.NewGuid())), Failure.InvalidInput),
            ("auditor", Cmd("ReverseTransfer", new Reverse(funding)), Failure.InvalidInput),
            ("bob", Cmd("ReverseTransfer", new Reverse(funding)), Failure.Forbidden)
        };
        foreach (var (subject, request, reason) in invalid)
        {
            var reply = await api.Invoke(subject, request);
            Assert.Equal(reason, reply.Error);
        }
        var after = api.Export("operator");
        Assert.Equal(original.Version, after.Version);
        Assert.Equal(original.State, after.State);

        var pay = Pay(20);
        Assert.Null((await api.Invoke("alice", pay)).Error);
        var reverse = Cmd("ReverseTransfer", new Reverse(pay.Id));
        Assert.Null((await api.Invoke("auditor", reverse)).Error);
        Assert.Equal(Failure.InvalidInput,
            (await api.Invoke("auditor", Cmd("ReverseTransfer", new Reverse(reverse.Id)))).Error);

        Assert.Null((await api.Invoke("admin", Cmd("OpenAccount", new Open("C", "USD", "alice")))).Error);
        Assert.Equal(Failure.InvalidInput,
            (await api.Invoke("alice", Cmd("Transfer", new Transfer("C", "B", "RUB", 1)))).Error);
        Assert.Null((await api.Invoke("admin", Cmd("CloseAccount", new Account("B")))).Error);
        Assert.Equal(Failure.InvalidInput, (await api.Invoke("bob",
            Cmd("Transfer", new Transfer("B", "A", "RUB", 1)))).Error);
        Assert.Equal(Failure.InvalidInput, (await api.Invoke("admin", Cmd("CloseAccount", new Account("B")))).Error);
        await Balances(api, 10000, 0);
    }

    [Theory]
    [InlineData("unpaired")]
    [InlineData("out of order")]
    [InlineData("duplicate operation")]
    [InlineData("unknown account")]
    [InlineData("unknown sender")]
    [InlineData("different sides")]
    [InlineData("closed with money")]
    [InlineData("invalid currency")]
    [InlineData("invalid owner")]
    [InlineData("invalid account id")]
    public async Task Ledger_rejects_state_with_corrupt_postings_or_accounts(string problem)
    {
        await using var api = Start(new MemoryStore());
        await Seed(api);
        Assert.Null((await api.Invoke("alice", Pay(20))).Error);
        var app = _root.Get<IApplication>();
        var state = Wire.Read<Book>(api.Export("operator").State);
        var corruptions = new Dictionary<string, Action>
        {
            ["unpaired"] = () => state.Journal.RemoveAt(3),
            ["out of order"] = () => state.Journal[2] = state.Journal[2] with { Version = 3 },
            ["duplicate operation"] = () => state.Journal[2] = state.Journal[2] with { Operation = state.Journal[0].Operation },
            ["unknown account"] = () => state.Journal[3] = state.Journal[3] with { Account = "missing" },
            ["unknown sender"] = () => state.Journal[2] = state.Journal[2] with { Account = "missing" },
            ["different sides"] = () => state.Journal[2] = state.Journal[2] with { Amount = -21 },
            ["closed with money"] = () => state.Accounts["A"] = state.Accounts["A"] with { Closed = true },
            ["invalid currency"] = () => state.Accounts["A"] = state.Accounts["A"] with { Currency = "GBP" },
            ["invalid owner"] = () => state.Accounts["A"] = state.Accounts["A"] with { Owner = " " },
            ["invalid account id"] = () => state.Accounts.Add("$fake", new AccountInfo("RUB", "alice"))
        };
        app.Validate(state);
        corruptions[problem]();
        Assert.Equal(Failure.InvalidInput, Assert.Throws<Rejection>(() => app.Validate(state)).Reason);
    }
}
