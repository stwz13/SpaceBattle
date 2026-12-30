namespace Platform.Contracts;

/// <summary>Restore into the addressed instance under its own admission and ownership rules.</summary>
public interface IInstanceRecovery
{
    Task RestoreAsync(string path);
}
