using Platform.Contracts;
using System.Reflection;

namespace Platform.Runtime;

public sealed class ApplicationProfile
{
    private readonly ILookup<(Type, int), Provider> _catalog;
    internal ApplicationProfile(Provider[] providers)
    {
        _catalog = providers.ToLookup(p => (p.Contract, p.Version));
        foreach (var group in _catalog)
            if (group.Count() > 1 && (group.Any(p => !p.Multiple) || group.Distinct().Count() != group.Count()))
                throw new InvalidOperationException($"Duplicate provider for {group.Key} in {string.Join(", ", group.Select(p => p.Module))}.");
        foreach (var provider in providers) Validate(provider, []);
    }

    internal IEnumerable<Provider> Providers => _catalog.SelectMany(group => group);

    internal Provider[] Select(Type type, int version, bool many, bool optional, string path)
    {
        var options = _catalog[(type, version)].ToArray();
        if (!many && (options.Length > 1 || options.Length == 0 && !optional))
            throw new InvalidOperationException($"{path} requires one {type.FullName} v{version}, found {options.Length}.");
        return options;
    }

    internal Provider[] Dependencies(ParameterInfo parameter, string path)
    {
        var type = parameter.ParameterType;
        var many = type.IsArray && type.IsSZArray;
        return Select(many ? type.GetElementType()! : type, parameter.GetCustomAttribute<RequiresAttribute>()?.Version ?? 1,
            many, parameter.HasDefaultValue, path);
    }

    private void Validate(Provider item, Provider[] parents)
    {
        var path = string.Join(" -> ", parents.Append(item).Select(p => p.Module + "/" + p.Implementation.Name));
        if (parents.Contains(item)) throw new InvalidOperationException($"Dependency cycle {path}.");
        if (parents.Length > 0 && parents[^1].Lifetime < item.Lifetime)
            throw new InvalidOperationException($"Captive dependency {path}.");
        foreach (var parameter in item.Constructor.GetParameters())
            foreach (var dependency in Dependencies(parameter, path)) Validate(dependency, [.. parents, item]);
    }

    public ProfileScope Start() => ProfileScope.Create(this, Lifetime.Process, null);
    public ValueTask<ProfileScope> StartAsync() => ProfileScope.CreateAsync(this, Lifetime.Process, null);
}
