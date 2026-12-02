namespace SpaceBattle.Lib;

internal sealed class OrderFailureClassification : IOrderFailureClassifier
{
    private readonly IOrderFailureClassifier[] _extensions;

    public OrderFailureClassification(IEnumerable<IOrderFailureClassifier> extensions)
    {
        ArgumentNullException.ThrowIfNull(extensions);
        _extensions = extensions.ToArray();
    }

    public OrderFailure Classify(Exception error)
    {
        foreach (var extension in _extensions)
        {
            if (extension.Classify(error) is { } failure)
                return failure;
        }

        return error switch
        {
            UnauthorizedAccessException => new OrderFailure(true, "forbidden"),
            MessageFormatException => new OrderFailure(true, "invalid_order"),
            KeyNotFoundException => new OrderFailure(true, "resource_not_found"),
            BattleFinishedException => new OrderFailure(true, "battle_finished"),
            InvalidOperationException => new OrderFailure(false, "operation_failed"),
            _ => new OrderFailure(false, "execution_failed")
        };
    }
}
