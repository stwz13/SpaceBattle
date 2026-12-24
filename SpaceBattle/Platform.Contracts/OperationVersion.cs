namespace Platform.Contracts;

/// <summary>Additional schema for an application operation. Schema one belongs to IApplication.</summary>
public sealed record OperationVersion(string Name, int Schema, IOperation Operation);
