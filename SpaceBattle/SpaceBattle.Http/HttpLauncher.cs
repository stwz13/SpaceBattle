using Platform.Runtime;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

/// <summary>Composition root for the executable only. The HTTP adapter requires an execution registration.</summary>
public static class HttpLauncher
{
    public static void Configure(IServiceCollection services)
    {
        services.AddShared<IWorkerHost>(provider =>
        {
            var options = provider.GetRequiredService<ServerOptions>();
            return new WorkerHostBuilder(options.Threads.ThreadCount, options.Queues.InboxCapacity,
                options.Placement.RingReplicas).WithPriority(options.Queues.PriorityQueues).Build();
        });
        services.AddShared<IExecutionRegistration>(provider =>
            new SharedWorkerExtension(provider.GetRequiredService<IWorkerHost>()));
    }
}
