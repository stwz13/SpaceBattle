using Platform.Contracts;

public sealed class RestoreInstance : ISharedCommand
{
    public string Name => "restore";

    public async Task<object> Execute(SharedRequest input, IInstanceAccess instances)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(input.Path);
        if (instances is not IRecoveryAccess recovery) throw new KeyNotFoundException("Recovery unavailable.");
        await recovery.Recovery(input).RestoreAsync(input.Path);
        return new { Restored = true };
    }
}
