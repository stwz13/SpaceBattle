using Platform.Contracts;

public sealed class TransferInstance : ISharedCommand
{
    public string Name => "transfer";

    public async Task<object> Execute(SharedRequest input, IInstanceAccess instances)
    {
        if (input.Id is not Guid id || id == Guid.Empty || string.IsNullOrWhiteSpace(input.Destination))
            throw new ArgumentException("Transfer requires Id and Destination.");
        return new { Receipt = await instances.Maintenance(input).TransferAsync(id, input.Destination) };
    }
}
