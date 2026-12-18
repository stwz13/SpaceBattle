namespace Platform.Contracts;

public sealed record Receipt(Guid OperationId, Failure? Rejection = null);
