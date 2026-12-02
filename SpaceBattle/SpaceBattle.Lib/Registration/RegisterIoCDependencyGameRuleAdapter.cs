namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyGameRuleAdapter : ICommand
{
    private readonly Func<IGameItem, object>? _factory;

    private RegisterIoCDependencyGameRuleAdapter(Type view, Func<IGameItem, object>? factory, string? kind = null)
    {
        View = view;
        _factory = factory;
        Kind = kind;
    }

    public Type View { get; }
    public string? Kind { get; }
    public bool IsGenerated => _factory is null;

    public static RegisterIoCDependencyGameRuleAdapter Generate<TView>() where TView : class
    {
        if (!InterfaceInspector.IsAdaptable(typeof(TView)))
            throw new ArgumentException($"'{typeof(TView)}' is not an adaptable property interface.");
        return new RegisterIoCDependencyGameRuleAdapter(typeof(TView), null);
    }

    public static RegisterIoCDependencyGameRuleAdapter Explicit<TView>(Func<IGameItem, TView> factory) where TView : class
    {
        ArgumentNullException.ThrowIfNull(factory);
        if (!typeof(TView).IsInterface) throw new ArgumentException($"'{typeof(TView)}' is not an interface.");
        return new RegisterIoCDependencyGameRuleAdapter(typeof(TView), item => factory(item));
    }

    public static RegisterIoCDependencyGameRuleAdapter ForKind<TView>(string kind, Func<IGameItem, TView> factory)
        where TView : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        var adapter = Explicit(factory);
        return new RegisterIoCDependencyGameRuleAdapter(adapter.View, adapter._factory, kind);
    }

    public void Execute()
    {
        if (_factory is null)
        {
            new RegisterIoCDependencyGeneratedAdapters([View], []).Execute();
            return;
        }

        if (Kind is { } kind)
        {
            new RegisterIoCDependencyKindAdapters(View, new Dictionary<string, RegisterIoCDependencyGameRuleAdapter>(StringComparer.Ordinal)
            {
                [kind] = this
            }).Execute();
            return;
        }
        IoCRegistrar.Register(GeneratedNames.AdapterDependency(View), Create);
    }

    internal object Create(object[] args) => args is [IGameItem item]
        ? _factory!(item) : throw new ArgumentException($"Adapter '{View}' requires one game item.");
}
