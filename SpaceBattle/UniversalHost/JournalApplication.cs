using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;

/// <summary>Adapts a state model and its named operations to the host lifecycle.</summary>
internal sealed class JournalApplication(Address address, Installation settings, IEnumerable<IApplicationModule> modules,
    string data, string subject, Func<ManagementContext, Task> ready) : IApplicationInstance
{
    public async Task<IServerSession> StartAsync(IWorkerHost host, string[] arguments)
    {
        var resources = new ResourceGroup();
        try
        {
            var builder = new ProfileBuilder().Add(new JournalStoresModule())
                .Add(new SharedExecutionModule(host.Workers, Wire.Write(address))).Add(ManagementProfile.Create());
            foreach (var module in modules) builder.Add(module);
            var scope = resources.Own(await builder.Build().StartAsync());
            var context = Open(scope, resources);
            var session = new JournalSession(address.Instance, JournalMaintenance.Create(context), resources,
                request => context.Instance.Invoke(subject, request, default));
            await ConsoleErrors.WithMappings(scope.GetAll<IErrorMapper<ConsoleFailure>>(), async () =>
            {
                if (arguments.Length > 0)
                    scope.Get<ManagementCommands>().Execute(arguments[0], context, arguments[1..]);
                else
                {
                    context.Instance.Recover();
                    await ready(context);
                }
            });
            return session;
        }
        catch
        {
            await resources.DisposeAsync();
            throw;
        }
    }

    private ManagementContext Open(ProfileScope scope, ResourceGroup resources)
    {
        var store = resources.Own(scope.Get<JournalStores>().Open(data));
        var access = scope.GetOptional<IAccess>() ?? new LocalAccess();
        var instance = resources.Own(new Instance(scope, address, settings.Fingerprint(), settings.Owner, store,
            access, metrics: scope.GetOptional<IMeasurements>()));
        var snapshots = new ModuleSnapshots(scope.Get<IApplication>(), scope.GetOptional<IStateCodec>());
        return new ManagementContext(instance, subject, snapshots, scope.GetOptional<ICheckpointCodec>() ??
            new JsonCheckpoint(), access, Console.Out);
    }
}
