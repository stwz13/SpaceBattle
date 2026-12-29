using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;

public static class RequestProfile
{
    public static async Task<IRequestSession> Start(Address address, string fingerprint, Owner owner,
        IEnumerable<IApplicationModule> modules, string data, string subject, IWorkerHost workers,
        Func<ManagementContext, Task> ready, ResourceGroup resources, string[] arguments)
    {
        var builder = new ProfileBuilder();
        foreach (var module in modules) builder.Add(module);
        builder.WhenProvided<IApplication>(new ModuleGroup("host.state",
            new JournalStoresModule(), new SharedExecutionModule(workers.Workers, Wire.Write(address)),
            ManagementProfile.Create(), new JournalModule(address, fingerprint, owner, data, subject, ready)));
        var scope = resources.Own(await builder.Build().StartAsync());
        return await ApplicationLauncher.Start(new RequestApplication(scope), workers, arguments, resources);
    }
}
