namespace Platform.Contracts;

public interface IModuleGroup : IApplicationModule
{
    IReadOnlyList<IApplicationModule> Members { get; }

    void IApplicationModule.Configure(IModuleRegistration registration)
    {
        foreach (var member in Members) member.Configure(registration);
    }
}
