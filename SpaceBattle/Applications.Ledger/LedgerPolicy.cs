namespace Applications.Ledger;

public sealed class LedgerPolicy : ILedgerPolicy
{
    internal static ILedgerPolicy Default { get; } = new LedgerPolicy();

    private readonly Dictionary<string, LedgerDuty> _duties = new(StringComparer.Ordinal)
    {
        ["admin"] = LedgerDuty.ManageAccounts,
        ["cashier"] = LedgerDuty.Fund,
        ["auditor"] = LedgerDuty.Reverse
    };
    private readonly HashSet<string> _currencies = new(StringComparer.Ordinal) { "RUB", "USD", "EUR" };

    public bool Allows(string subject, LedgerDuty duty) =>
        _duties.TryGetValue(subject, out var granted) && granted == duty;

    public bool Supports(string currency) => _currencies.Contains(currency);
}
