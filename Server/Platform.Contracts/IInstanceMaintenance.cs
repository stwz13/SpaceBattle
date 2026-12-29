namespace Platform.Contracts;

/// <summary>Full management handle for providers offering both checkpoint and transfer.</summary>
public interface IInstanceMaintenance : IInstanceSnapshot, IInstanceTransfer;
