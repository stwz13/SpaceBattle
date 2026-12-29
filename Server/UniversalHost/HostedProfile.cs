using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;

internal static class HostedProfile
{
    internal static async Task RunAsync(string profilePath, string[] arguments)
    {
        var path = Path.GetFullPath(profilePath);
        var profile = Wire.Read<Installation>(File.ReadAllText(path));
        using var packages = InstallationPackages.Open(path, profile);
        await using var resources = new ResourceGroup();
        var workers = resources.Own(profile.Workers.Create());
        var builder = new ProfileBuilder();
        foreach (var module in packages.HostedModules(profile)) builder.Add(module);
        var root = resources.Own(await builder.Build().StartAsync());
        await ConsoleErrors.WithMappings(root.GetAll<IErrorMapper<ConsoleFailure>>(), async () =>
        {
            var session = resources.Own(await root.Get<IApplicationInstance>().StartAsync(new WorkerAccess(workers), arguments));
            var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = session.Stopping.Register(() => stopped.TrySetResult());
            await stopped.Task;
        });
    }
}
