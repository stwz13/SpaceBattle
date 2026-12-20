using Platform.Contracts;

namespace Adapters.Execution;

internal sealed class GetOperation : IReceiptQuery
{
    public string Name => nameof(GetOperation);
    public string? Project(string? value) => value;
}
