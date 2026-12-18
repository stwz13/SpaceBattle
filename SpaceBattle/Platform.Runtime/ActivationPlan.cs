using System.Reflection;

namespace Platform.Runtime;

internal sealed class ActivationPlan
{
    private readonly ConstructorInfo _constructor;
    private readonly IServiceActivator _activator;
    private readonly Func<Func<Provider, object>, object?>[] _arguments;

    public ActivationPlan(Provider entry, ApplicationProfile profile, IServiceActivator activator)
    {
        _constructor = entry.Constructor;
        _activator = activator;
        _arguments = _constructor.GetParameters().Select(parameter =>
            Bind(parameter, profile.Dependencies(parameter, entry.Module))).ToArray();
    }

    private static Func<Func<Provider, object>, object?> Bind(ParameterInfo parameter, Provider[] providers)
    {
        if (!parameter.ParameterType.IsSZArray)
            return resolve => providers.Length == 0 ? parameter.DefaultValue : resolve(providers[0]);
        var element = parameter.ParameterType.GetElementType()!;
        return resolve =>
        {
            var values = Array.CreateInstance(element, providers.Length);
            foreach (var index in Enumerable.Range(0, providers.Length)) values.SetValue(resolve(providers[index]), index);
            return values;
        };
    }

    public object Create(Func<Provider, object> resolve)
    {
        var value = _activator.Create(_constructor, _arguments.Select(argument => argument(resolve)).ToArray());
        if (!_constructor.DeclaringType!.IsInstanceOfType(value))
            throw new InvalidOperationException($"Unexpected service for {_constructor.DeclaringType}.");
        return value!;
    }
}
