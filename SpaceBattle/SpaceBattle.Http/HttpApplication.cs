namespace SpaceBattle.Http;

public static class HttpApplication
{
    public static WebApplication Build(WebApplicationBuilder builder, Action<IServiceCollection> configure)
    {
        configure(builder.Services);
        HostComposition.Configure(builder.Services, builder.Configuration);
        var app = builder.Build();
        ApiEndpoints.Map(app);
        foreach (var routes in app.Services.GetServices<IHttpRouteModule>()) routes.Map(app);
        return app;
    }
}
