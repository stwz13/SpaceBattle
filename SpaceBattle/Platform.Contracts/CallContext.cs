namespace Platform.Contracts;

public sealed record CallContext
{
    public CallContext(string applicationId, string instanceId, Guid operationId, string subject,
        int commandVersion = 1, long? expectedVersion = null, CancellationToken cancellation = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(instanceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);
        if (operationId == Guid.Empty) throw new ArgumentException("Operation ID required.", nameof(operationId));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(commandVersion);
        if (expectedVersion < 0) throw new ArgumentOutOfRangeException(nameof(expectedVersion));
        ApplicationId = applicationId;
        InstanceId = instanceId;
        OperationId = operationId;
        Subject = subject;
        CommandVersion = commandVersion;
        ExpectedVersion = expectedVersion;
        Cancellation = cancellation;
    }

    public string ApplicationId { get; }
    public string InstanceId { get; }
    public Guid OperationId { get; }
    public string Subject { get; }
    public int CommandVersion { get; }
    public long? ExpectedVersion { get; }
    public CancellationToken Cancellation { get; }
}
