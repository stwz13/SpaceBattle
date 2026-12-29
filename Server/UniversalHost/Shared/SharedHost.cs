using Adapters.Execution;
using Platform.Runtime;

public static class SharedHost
{
    public static async Task RunAsync(string manifest, string data, string subject, string[] arguments)
    {
        var path = Path.GetFullPath(manifest);
        var profile = Wire.Read<SharedProfile>(File.ReadAllText(path));
        var settings = new WorkerSettings(profile.Threads, profile.Capacity, profile.Replicas, profile.PriorityQueues);
        await new ApplicationHost(settings, (workers, lifetime, args) =>
            Start(path, profile, data, subject, workers, lifetime, args)).RunAsync(arguments);
    }

    private static async Task Start(string path, SharedProfile profile, string data, string subject,
        WorkerHost workers, ResourceGroup lifetime, string[] arguments)
    {
        var host = new SharedComposition(lifetime, data, subject, new WorkerAccess(workers),
            new TransportBindings(profile, file => Load(file).Packages.Modules));
        var (session, console) = await host.Start(profile.Hosted is { } hosted ? Hosted(hosted) : null,
            arguments, new WorkerControlModule(workers));
        await host.StartNamed(console, profile.HostedInstances, Hosted);
        await host.AttachAll(profile.Applications.Select(entry =>
        {
            var (settings, packages) = Load(entry.Value);
            return (entry.Key, packages.ApplicationId, settings, packages.Modules);
        }));
        await console.Run(Console.In, Console.Out, profile.ShutdownToken(session.Stopping));

        IEnumerable<Platform.Contracts.IApplicationModule> Hosted(string relative)
        {
            var (settings, packages) = Load(relative);
            return packages.HostedModules(settings);
        }

        (Installation Settings, InstallationPackages Packages) Load(string relative)
        {
            var file = Path.GetFullPath(relative, Path.GetDirectoryName(path)!);
            var settings = Wire.Read<Installation>(File.ReadAllText(file));
            return (settings, lifetime.Own(InstallationPackages.Open(file, settings)));
        }
    }
}
