namespace Platform.Runtime;

/// <summary>An explicit negative decision permits rollback. Silence never does.</summary>
public sealed class CommitConfirmation(int attempts, TimeSpan delay, Func<UncertainCommitException> uncertain)
{
    public async Task<bool> Resolve(Func<Task<bool?>> confirm)
    {
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                if (await confirm().ConfigureAwait(false) is bool decision) return decision;
            }
            catch (IOException) { }
            if (attempt < attempts) await Task.Delay(delay).ConfigureAwait(false);
        }
        throw uncertain();
    }
}
