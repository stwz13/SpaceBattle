using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;

public sealed class SharedComposition(ResourceGroup lifetime, string data, string subject, IWorkerHost workers)
{
    public InstanceRegistry Registry { get; } = new();

    public async Task<(IServerSession Session, SharedConsole Console)> Start(IEnumerable<IApplicationModule>? modules, string[] arguments)
    {
        var scope = await Activate(new ProfileBuilder().Add(new SharedCommandsModule()), modules ?? []);
        var commands = scope.GetAll<ISharedCommand>();
        IServerSession session = modules is null
            ? new ConsoleSession()
            : lifetime.Own(await scope.Get<IApplicationInstance>().StartAsync(workers, arguments));
        var access = new InstanceAccess(session, Registry, subject, scope.GetOptional<IAccess>() ?? new LocalAccess());
        return (session, new SharedConsole(commands, access));
    }

    public async Task Connect(SharedConsole console, IReadOnlyDictionary<string, TransportProfile> profiles,
        Func<string, IEnumerable<IApplicationModule>> load)
    {
        foreach (var (name, profile) in profiles)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            var (session, endpoint) = await Start(load(profile.Profile), profile.Arguments);
            console.Map(name, endpoint, session.Stopping);
        }
    }

    public async Task AttachAll(
        IEnumerable<(string Alias, string Application, Installation Settings, IEnumerable<IApplicationModule> Modules)> profiles)
    {
        foreach (var (alias, application, settings, modules) in profiles)
            await Attach(alias, application, settings, modules);
    }

    private async Task Attach(string alias, string application, Installation settings,
        IEnumerable<IApplicationModule> modules)
    {
        var address = new Address(application, settings.Tenant, settings.Instance);
        var services = new ProfileBuilder().Add(new JournalStoresModule())
            .Add(new SharedExecutionModule(workers.Workers, Wire.Write(address)));
        var scope = await Activate(services, modules);
        var store = lifetime.Own(scope.Get<JournalStores>().Open(data));
        var access = scope.GetOptional<IAccess>() ?? new LocalAccess();
        var instance = lifetime.Own(new Instance(scope, address, settings.Fingerprint(), settings.Owner, store,
            access, metrics: scope.GetOptional<IMeasurements>()));
        var snapshots = new ModuleSnapshots(scope.Get<IApplication>(), scope.GetOptional<IStateCodec>());
        var context = new ManagementContext(instance, subject, snapshots, scope.GetOptional<ICheckpointCodec>() ??
            new JsonCheckpoint(), access, Console.Out);
        Registry.Add(alias, address, new JournalMaintenance(context),
            request => instance.Invoke(subject, request, default));
        instance.Recover();
    }

    private async Task<ProfileScope> Activate(ProfileBuilder builder, IEnumerable<IApplicationModule> modules)
    {
        foreach (var module in modules) builder.Add(module);
        return lifetime.Own(await builder.Build().StartAsync());
    }
}
