using Platform.Contracts;

namespace Platform.Runtime;

internal sealed class ModuleCompatibility
{
    private const int NativeVersion = 1;
    private readonly Dictionary<int, IModuleSdkAdapter> _adapters = [];

    internal ModuleCompatibility(IEnumerable<IModuleSdkAdapter> adapters)
    {
        foreach (var adapter in adapters)
        {
            if (adapter.SdkVersion != NativeVersion || adapter.SourceVersion <= NativeVersion ||
                !_adapters.TryAdd(adapter.SourceVersion, adapter))
                throw new InvalidOperationException($"Invalid or duplicate SDK adapter for {adapter.SourceVersion}.");
        }
    }

    internal IApplicationModule Resolve(IApplicationModule source, string trace)
    {
        if (source.SdkVersion == NativeVersion) return source;
        if (!_adapters.TryGetValue(source.SdkVersion, out var adapter))
            throw new InvalidOperationException($"Incompatible SDK in {trace}.");
        var result = adapter.Adapt(source);
        if (result is null || result.SdkVersion != NativeVersion || result.Id != source.Id)
            throw new InvalidOperationException($"Invalid SDK adaptation in {trace}.");
        return result;
    }
}
