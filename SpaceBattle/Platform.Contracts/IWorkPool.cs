namespace Platform.Contracts;

/// <summary>Execute an operation once on the worker selected for an instance.</summary>
public interface IWorkPool
{
    Task<T> Run<T>(string key, Func<T> operation, CancellationToken cancellation);
}
