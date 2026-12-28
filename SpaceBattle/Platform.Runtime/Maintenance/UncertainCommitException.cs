namespace Platform.Runtime;

/// <summary>The peer may have committed. Retry only the original preparation.</summary>
public class UncertainCommitException(string message) : IOException(message);
