using Platform.Runtime;

internal sealed class ApplicationHost(WorkerSettings settings, Func<WorkerHost, ResourceGroup, string[], Task> run)
{
    public async Task RunAsync(string[] arguments)
    {
        await using var lifetime = new ResourceGroup();
        var workers = lifetime.Own(settings.Create());
        await run(workers, lifetime, arguments);
    }
}
