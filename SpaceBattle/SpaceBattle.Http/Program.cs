namespace SpaceBattle.Http;

public partial class Program
{
    public static void Main(string[] args)
    {
        Build(args, HttpLauncher.Configure).Run();
    }

    public static WebApplication Build(string[] args, Action<IServiceCollection> configure)
    {
        var builder = WebApplication.CreateBuilder(args);
        configure(builder.Services);
        HostComposition.Configure(builder.Services, builder.Configuration);
        var app = builder.Build();
        ApiEndpoints.Map(app);
        foreach (var routes in app.Services.GetServices<IHttpRouteModule>()) routes.Map(app);
        return app;
    }
}
