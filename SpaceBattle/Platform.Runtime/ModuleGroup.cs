using Platform.Contracts;
using System.Reflection;

namespace Platform.Runtime;

public sealed class ModuleGroup(string id, params IApplicationModule[] members) : IApplicationModule
{
    public string Id { get; } = id;
    public int SdkVersion => 1;
    internal IReadOnlyList<IApplicationModule> Members { get; } = Array.AsReadOnly(members.ToArray());
    public void Configure(IModuleRegistration registration)
    {
        foreach (var member in Members) member.Configure(registration);
    }
}
