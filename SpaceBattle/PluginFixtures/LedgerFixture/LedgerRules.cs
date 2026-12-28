using Platform.Contracts;

namespace LedgerFixture;

internal static class LedgerRules
{
    internal static bool Valid(string value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 64 && !value.StartsWith('$');
    internal static void Require(bool condition)
    {
        if (!condition) throw new Rejection(Failure.InvalidInput);
    }
}
