using Platform.Contracts;

public sealed class InvokeInstance : ISharedCommand
{
    public string Name => "invoke";

    public async Task<object> Execute(SharedRequest input, IInstanceAccess instances)
    {
        if (input.Hosted) throw new ArgumentException("Use the hosted application transport.");
        return await instances.Invoke(input.Target, input.Request ?? throw new ArgumentException("Request required."));
    }
}
