using Platform.Contracts;
using Platform.Runtime;

internal static class HostedProfile
{
    internal static async Task Start(Installation profile, InstallationPackages packages,
        WorkerHost workers, ResourceGroup resources, string[] arguments)
    {
        var builder = new ProfileBuilder();
        foreach (var module in packages.HostedModules(profile)) builder.Add(module);
        var root = resources.Own(await builder.Build().StartAsync());
        await ConsoleErrors.WithMappings(root.GetAll<IErrorMapper<ConsoleFailure>>(), async () =>
        {
            var session = await ApplicationLauncher.Start(root.Get<IApplicationInstance>(),
                new WorkerAccess(workers), arguments, resources);
            var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = session.Stopping.Register(() => stopped.TrySetResult());
            await stopped.Task;
        });
    }
}
