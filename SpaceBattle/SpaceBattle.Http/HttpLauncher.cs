using Platform.Runtime;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

/// <summary>Composition root for the executable only. The HTTP adapter requires an execution registration.</summary>
public static class HttpLauncher
{
    public static void Configure(IServiceCollection services)
    {
        services.AddShared<WorkerHost>(provider =>
        {
            var options = provider.GetRequiredService<ServerOptions>();
            return new WorkerHostBuilder(options.Threads.ThreadCount, options.Queues.InboxCapacity,
                options.Placement.RingReplicas).WithPriority(options.Queues.PriorityQueues).Build();
        });
        services.AddShared(provider => new SharedWorkerExtension(new WorkerAccess(provider.GetRequiredService<WorkerHost>())));
        services.AddShared<IExecutionRegistration>(provider => provider.GetRequiredService<SharedWorkerExtension>());
        services.AddShared<IServerExtension>(provider => provider.GetRequiredService<SharedWorkerExtension>());
    }
}
