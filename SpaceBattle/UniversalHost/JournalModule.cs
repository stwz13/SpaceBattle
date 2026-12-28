using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;

internal sealed class JournalModule(Address address, Installation settings, IApplicationModule[] modules,
    string data, string subject, Func<ManagementContext, Task> ready) : IApplicationModule
{
    public string Id => "host.journal";
    public int SdkVersion => 1;

    public void Configure(IModuleRegistration registration) =>
        registration.ProvideFactory<IApplicationInstance, JournalApplication>(
            () => new JournalApplication(address, settings, modules, data, subject, ready), Lifetime.Process);

    public ProfileBuilder Profile()
    {
        var builder = new ProfileBuilder();
        if (!modules.OfType<IAddressedModule>().Any()) return builder.Add(this);
        foreach (var module in modules) builder.Add(module);
        return builder;
    }
}
