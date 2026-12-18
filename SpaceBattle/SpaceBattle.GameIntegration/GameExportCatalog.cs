using SpaceBattle.Lib;
using SpaceBattle.Contracts;

namespace SpaceBattle.Modules;

internal sealed class GameExportCatalog
{
    private readonly IGameExportAdapter[] _entries;
    public GameExportCatalog(IEnumerable<IGameCapability> capabilities, IEnumerable<IGameExportAdapter> extensions)
    {
        var registered = capabilities.ToArray();
        IGameCapability[] available = registered.OfType<IMatchSchedules>().Any()
            ? registered : [new MatchSchedules(), .. registered];
        _entries = [
            new GameExportAdapter<IGamePlugin>(30, plugin => plugin),
            new GameExportAdapter<IGameModule>(20, module => new GameModuleAdapter(module)),
            new GameExportAdapter<IDataGameModule>(10, module =>
                new GameModuleAdapter(new JsonModuleAdapter(module) { Capabilities = available })),
            .. extensions
        ];
    }

    public IEnumerable<Func<IGamePlugin>> Bind(Type type)
    {
        if (!type.IsClass || type.IsAbstract || type.ContainsGenericParameters) yield break;
        var matches = _entries.Where(adapter => adapter.Supports(type))
            .OrderByDescending(adapter => adapter.Priority).ToArray();
        if (matches.Length == 0) yield break;
        if (matches.Length > 1 && matches[0].Priority == matches[1].Priority)
            throw new FormatException($"Ambiguous game adapters for {type.FullName}.");
        yield return () => matches[0].Create(type);
    }
}
