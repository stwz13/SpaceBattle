namespace Platform.Runtime;

/// <summary>Stable logical identity, independent of process, pool size and transport.</summary>
public sealed record CheckpointScope(string Application, string Tenant, long Generation);
