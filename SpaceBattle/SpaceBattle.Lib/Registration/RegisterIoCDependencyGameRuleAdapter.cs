using App;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyGameRuleAdapter : ICommand
{
    private readonly Func<IGameItem, object>? _factory;

    private RegisterIoCDependencyGameRuleAdapter(Type view, Func<IGameItem, object>? factory)
    {
        View = view;
        _factory = factory;
    }

    public Type View { get; }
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

    public void Execute()
    {
        if (_factory is null)
        {
            new RegisterIoCDependencyGeneratedAdapters([View], []).Execute();
            return;
        }

        Ioc.Resolve<App.ICommand>("IoC.Register", GeneratedNames.AdapterDependency(View), (Func<object[], object>)(args =>
            args is [IGameItem item] ? _factory(item)
                : throw new ArgumentException($"Adapter '{View}' requires one game item."))).Execute();
    }
}
