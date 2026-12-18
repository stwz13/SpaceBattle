using Platform.Contracts;
using System.Reflection;

namespace Platform.Runtime;

public sealed class ProfileBuilder
{
    private readonly List<IApplicationModule> _modules = [];

    public ProfileBuilder Add(IApplicationModule module)
    {
        ArgumentNullException.ThrowIfNull(module);
        _modules.Add(module);
        return this;
    }

    public ApplicationProfile Build()
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var providers = new List<Provider>();
        void Visit(IApplicationModule module)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(module.Id);
            if (!ids.Add(module.Id) || module.SdkVersion != 1)
                throw new InvalidOperationException($"Duplicate module or incompatible SDK in {module.Id}.");
            if (module is ModuleGroup group)
            {
                foreach (var member in group.Members) Visit(member);
                return;
            }
            module.Configure(new Registration(module.Id, providers));
        }
        foreach (var module in _modules) Visit(module);
        return new ApplicationProfile(providers.ToArray());
    }
}
