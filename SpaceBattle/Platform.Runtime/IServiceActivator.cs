using System.Reflection;

namespace Platform.Runtime;

public interface IServiceActivator
{
    object Create(ConstructorInfo constructor, object?[] arguments);
}
