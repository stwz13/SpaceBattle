using System.Reflection;

namespace Platform.Runtime;

internal sealed class ConstructorActivator : IServiceActivator
{
    public object Create(ConstructorInfo constructor, object?[] arguments) => constructor.Invoke(arguments);
}
