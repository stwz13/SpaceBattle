using System.Text.RegularExpressions;

namespace Adapters.Execution;

internal static class SnapshotDestination
{
    // Journal keys are SHA-256 hex names. Reserve them even through a directory alias.
    private static readonly Regex Reserved = new(
        @"\A[0-9a-f]{64}(?:\.lock|\.previous)?\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static string Check(string path)
    {
        var absolute = Path.GetFullPath(path);
        var name = Path.GetFileName(absolute).TrimEnd(' ', '.');
        if (Reserved.IsMatch(name) || name.Contains(':'))
            throw new IOException("Reserved journal destination.");

        foreach (var file in new[] { absolute, absolute + ".previous", absolute + ".lock" })
            if (new FileInfo(file).LinkTarget != null)
                throw new IOException("Snapshot destination must not be a symbolic link.");
        return absolute;
    }
}
