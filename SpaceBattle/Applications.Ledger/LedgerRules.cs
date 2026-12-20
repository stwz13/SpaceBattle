using Platform.Contracts;

namespace Applications.Ledger;

internal static class LedgerRules
{
    internal static bool Valid(string value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 64 && !value.StartsWith('$');
    internal static void Require(bool condition)
    {
        if (!condition) throw new Rejection(Failure.InvalidInput);
    }
}
