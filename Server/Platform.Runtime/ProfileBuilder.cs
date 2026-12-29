using Platform.Contracts;
using System.Reflection;

namespace Platform.Runtime;

public sealed class ProfileBuilder
{
    private readonly ILifetimePolicy _lifetimes;

    public ProfileBuilder() : this(new ScopeHierarchy()) { }

    public ProfileBuilder(ILifetimePolicy lifetimes) =>
        _lifetimes = lifetimes ?? throw new ArgumentNullException(nameof(lifetimes));

    private readonly List<IApplicationModule> _modules = [];

    private readonly List<(Type Contract, IApplicationModule Module)> _conditional = [];

    public ProfileBuilder WhenProvided<T>(IApplicationModule module) where T : class
    {
        ArgumentNullException.ThrowIfNull(module);
        _conditional.Add((typeof(T), module));
        return this;
    }

    public ProfileBuilder Add(IApplicationModule module)
    {
        ArgumentNullException.ThrowIfNull(module);
        _modules.Add(module);
        return this;
    }

    public ApplicationProfile Build() => Build(new ConstructorActivator());

    public ApplicationProfile Build(IServiceActivator activator)
    {
        ArgumentNullException.ThrowIfNull(activator);
        var compatibility = new ModuleCompatibility(_modules.OfType<IModuleSdkAdapter>());
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var providers = new List<Provider>();
        var path = new Stack<string>();
        void Visit(IApplicationModule module)
        {
            ArgumentNullException.ThrowIfNull(module);
            ArgumentException.ThrowIfNullOrWhiteSpace(module.Id);
            var trace = string.Join(" -> ", path.Reverse().Append(module.Id));
            if (path.Contains(module.Id)) throw new InvalidOperationException($"Module cycle {trace}.");
            if (!ids.Add(module.Id)) throw new InvalidOperationException($"Duplicate module {trace}.");
            module = compatibility.Resolve(module, trace);
            if (module is IModuleGroup group)
            {
                path.Push(module.Id);
                foreach (var member in group.Members) Visit(member);
                path.Pop();
                return;
            }
            module.Configure(new Registration(module.Id, providers, _lifetimes));
        }
        foreach (var module in _modules) Visit(module);
        var contracts = providers.Select(provider => provider.Contract).ToHashSet();
        foreach (var entry in _conditional.Where(entry => contracts.Contains(entry.Contract))) Visit(entry.Module);
        return new ApplicationProfile(providers.ToArray(), activator, _lifetimes);
    }
}
