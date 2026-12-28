using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;

internal static class RequestProfile
{
    public static ValueTask<ProfileScope> Open(Address address, Installation settings,
        IEnumerable<IApplicationModule> modules, string data, string subject, IWorkerHost workers,
        Func<ManagementContext, Task> ready)
    {
        var builder = new ProfileBuilder();
        foreach (var module in modules) builder.Add(module);
        builder.WhenProvided<IApplication>(new ModuleGroup("host.state",
            new JournalStoresModule(), new SharedExecutionModule(workers.Workers, Wire.Write(address)),
            ManagementProfile.Create(), new JournalModule(address, settings, data, subject, ready)));
        return builder.Build().StartAsync();
    }
}
