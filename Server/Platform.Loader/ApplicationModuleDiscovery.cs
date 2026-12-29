using Platform.Contracts;

namespace Platform.Loader;

public static class ApplicationModuleDiscovery
{
    public static bool IsModule(Type type) => type.IsClass && !type.IsAbstract && !type.ContainsGenericParameters &&
        typeof(IApplicationModule).IsAssignableFrom(type);

    public static IApplicationModule[] Create(IEnumerable<Type> types)
    {
        ArgumentNullException.ThrowIfNull(types);
        return types.Where(IsModule).OrderBy(type => type.FullName, StringComparer.Ordinal)
            .Select(type => type.GetConstructor(Type.EmptyTypes) is { } constructor
                ? (IApplicationModule)constructor.Invoke(null)
                : throw new InvalidDataException($"Missing entry constructor for {type.Name}.")).ToArray();
    }
}
