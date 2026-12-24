using Platform.Contracts;

internal sealed class ConsoleReport(ConsoleFailure failure, Exception cause) : Exception(failure.Message, cause)
{
    internal ConsoleFailure Failure { get; } = failure;
}
