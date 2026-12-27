using Platform.Contracts;

public sealed class SaveInstance : ISharedCommand
{
    public string Name => "save";

    public async Task<object> Execute(SharedRequest input, IInstanceAccess instances)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(input.Path);
        await instances.Maintenance(input).SaveAsync(input.Path);
        return new { Saved = true };
    }
}
