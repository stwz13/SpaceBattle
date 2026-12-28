using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;

public sealed class SharedComposition(ResourceGroup lifetime, string data, string subject, IWorkerHost workers)
{
    public InstanceRegistry Registry { get; } = new();

    public async Task<(IServerSession Session, SharedConsole Console)> Start(IEnumerable<IApplicationModule>? modules,
        string[] arguments, params IApplicationModule[] controls)
    {
        var builder = new ProfileBuilder().Add(new SharedCommandsModule());
        foreach (var control in controls) builder.Add(control);
        var scope = await Activate(builder, modules ?? []);
        var commands = scope.GetAll<ISharedCommand>();
        IServerSession session = modules is null
            ? new EmptySession(default)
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

    public async Task<IServerSession> Attach(string alias, string application, Installation settings,
        IEnumerable<IApplicationModule> modules)
    {
        var address = new Address(application, settings.Tenant, settings.Instance);
        IApplicationInstance app = new JournalApplication(address, settings, modules, data, subject, (context, session) =>
        {
            Registry.Add(alias, address, session.ForInstance(address.Instance),
                request => context.Instance.Invoke(subject, request, default));
            return Task.CompletedTask;
        });
        return lifetime.Own(await app.StartAsync(workers, []));
    }

    private async Task<ProfileScope> Activate(ProfileBuilder builder, IEnumerable<IApplicationModule> modules)
    {
        foreach (var module in modules) builder.Add(module);
        return lifetime.Own(await builder.Build().StartAsync());
    }
}
