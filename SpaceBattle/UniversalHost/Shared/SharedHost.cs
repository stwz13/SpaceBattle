using Adapters.Execution;
using Platform.Runtime;

public static class SharedHost
{
    public static async Task RunAsync(string manifest, string data, string subject, string[] arguments)
    {
        var path = Path.GetFullPath(manifest);
        var profile = Wire.Read<SharedProfile>(File.ReadAllText(path));
        var lifetime = new ResourceGroup();
        try
        {
            var workers = lifetime.Own(new WorkerHost(profile.Threads, profile.Capacity, profile.Replicas));
            var host = new SharedComposition(lifetime, data, subject, workers);
            var (session, console) = await host.Start(profile.Hosted is { } hosted ? Load(hosted).Packages.Modules : [], arguments);
            await host.AttachAll(session, profile.Applications.Select(entry =>
            {
                var (settings, packages) = Load(entry.Value);
                return (entry.Key, packages.ApplicationId, settings, packages.Modules);
            }));
            await console.Run(Console.In, Console.Out, session.Stopping);
        }
        finally { await lifetime.DisposeAsync(); }

        (Installation Settings, InstallationPackages Packages) Load(string relative)
        {
            var file = Path.GetFullPath(relative, Path.GetDirectoryName(path)!);
            var settings = Wire.Read<Installation>(File.ReadAllText(file));
            return (settings, lifetime.Own(InstallationPackages.Open(file, settings)));
        }
    }
}
