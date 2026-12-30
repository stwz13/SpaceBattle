namespace Platform.Contracts;

/// <summary>Prepared transfers need the destination's existing takeover protocol.</summary>
public sealed record TransferReceipt(Guid Id, string Destination, bool Committed, string? Preparation = null);
