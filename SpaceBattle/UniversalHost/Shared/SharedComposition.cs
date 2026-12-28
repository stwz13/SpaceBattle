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
        var resources = new ResourceGroup();
        try
        {
            foreach (var module in modules ?? []) builder.Add(module);
            var scope = resources.Own(await builder.Build().StartAsync());
            var commands = scope.GetAll<ISharedCommand>();
            var policy = scope.GetOptional<IAccess>() ?? new LocalAccess();
            var active = modules is null
                ? new EmptySession(default)
                : await StartSession(scope, resources, arguments);
            var session = lifetime.Own(new RegisteredSession(active, resources));
            var access = new InstanceAccess(session, Registry, subject, policy);
            return (session, new SharedConsole(commands, access));
        }
        catch
        {
            await resources.DisposeAsync();
            throw;
        }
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
        var module = new JournalModule(address, settings, modules.ToArray(), data, subject, _ => Task.CompletedTask);
        var resources = new ResourceGroup();
        try
        {
            var scope = resources.Own(await module.Profile().Build().StartAsync());
            var session = await StartSession(scope, resources, []);
            resources.Own(Registry.Publish(alias, address, (IRequestSession)session));
            return lifetime.Own(new RegisteredSession(session, resources));
        }
        catch
        {
            await resources.DisposeAsync();
            throw;
        }
    }

    private async Task<IServerSession> StartSession(ProfileScope scope, ResourceGroup resources, string[] arguments)
    {
        var app = scope.Get<IApplicationInstance>();
        var session = await app.StartAsync(new WorkerAccess(workers), arguments);
        // Process providers are already owned by their scope.
        return ReferenceEquals(app, session) ? session : resources.Own(session);
    }
}
