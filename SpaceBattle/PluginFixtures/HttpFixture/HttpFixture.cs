using Platform.Runtime;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class HttpFixture
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Configuration.Sources.Insert(0, new Microsoft.Extensions.Configuration.Json.JsonConfigurationSource
        {
            Path = "appsettings.json",
            FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(AppContext.BaseDirectory)
        });
        HttpApplication.Build(builder, Configure).Run();
    }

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
