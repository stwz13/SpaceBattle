using Platform.Runtime;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class HttpFixture
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args, ApplicationName = typeof(HttpApplication).Assembly.GetName().Name
        });
        builder.Configuration.Sources.Insert(0, new Microsoft.Extensions.Configuration.Json.JsonConfigurationSource
        {
            Path = "appsettings.json",
            FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(AppContext.BaseDirectory)
        });
        Configure(builder.Services);
        FixtureComposition.Configure(builder.Services, builder.Configuration);
        var app = builder.Build();
        HttpApplication.Map(app);
        app.Run();
    }

    public static void Configure(IServiceCollection services)
    {
        services.AddShared(provider => provider.GetRequiredService<IConfiguration>()
            .GetSection("Workers").Get<WorkerSettings>() ?? new WorkerSettings(2, PriorityQueues: true));
        services.AddShared(provider => provider.GetRequiredService<WorkerSettings>().Create());
        services.AddShared(provider => new SharedWorkerExtension(new WorkerAccess(provider.GetRequiredService<WorkerHost>())));
        services.AddShared<IExecutionRegistration>(provider => provider.GetRequiredService<SharedWorkerExtension>());
        services.AddShared<IBattleExtension>(provider => provider.GetRequiredService<SharedWorkerExtension>());
    }
}
