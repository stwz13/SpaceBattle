using System.Reflection;

namespace Platform.Loader;

public interface IContractResolver
{
    Assembly? Resolve(AssemblyName name);
}
