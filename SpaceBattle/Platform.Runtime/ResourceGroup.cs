namespace Platform.Runtime;

/// <summary>Single-owner composition. Release child resources before their providers, including on partial startup.</summary>
public sealed class ResourceGroup : IAsyncDisposable
{
    private readonly ScopeResources _resources = new();

    public T Own<T>(T resource) where T : class
    {
        ObjectDisposedException.ThrowIf(_resources.Closing, this);
        _resources.Own(resource);
        return resource;
    }

    public ValueTask DisposeAsync() => new(_resources.Close(true));
}
