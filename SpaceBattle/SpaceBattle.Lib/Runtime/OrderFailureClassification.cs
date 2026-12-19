namespace SpaceBattle.Lib;

internal sealed class OrderFailureClassification : IOrderFailureClassifier
{
    private static readonly IOrderFailureClassifier[] DefaultClassifiers =
    [
        new ExceptionClassification<UnauthorizedAccessException>(new(true, "forbidden")),
        new ExceptionClassification<MessageFormatException>(new(true, "invalid_order")),
        new ExceptionClassification<KeyNotFoundException>(new(true, "resource_not_found")),
        new ExceptionClassification<InvalidOperationException>(new(false, "operation_failed")),
    ];

    private readonly IOrderFailureClassifier[] _classifiers;

    public OrderFailureClassification(IEnumerable<IOrderFailureClassifier> extensions)
    {
        ArgumentNullException.ThrowIfNull(extensions);
        _classifiers = extensions.Concat(DefaultClassifiers).ToArray();
    }

    public OrderFailure Classify(Exception error)
    {
        foreach (var classifier in _classifiers)
        {
            if (classifier.Classify(error) is { } failure)
                return failure;
        }

        return new OrderFailure(false, "execution_failed");
    }

    private sealed class ExceptionClassification<TException>(OrderFailure failure) : IOrderFailureClassifier
        where TException : Exception
    {
        public OrderFailure? Classify(Exception error) => error is TException ? failure : null;
    }
}
