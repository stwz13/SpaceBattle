using App;

namespace Platform.Runtime;

/// <summary>Typed registration in the current worker composition scope.</summary>
public sealed class WorkerDependency<T>(string name) where T : class
{
    private readonly string _key = "Workers." + name;

    public void Register(Func<T> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        Ioc.Resolve<App.ICommand>("IoC.Register", _key, (object[] _) => factory()).Execute();
    }

    public T Resolve() => Ioc.Resolve<T>(_key);
}
