namespace SpaceBattle.Http;

public static class HttpApplication
{
    public static void Map(WebApplication app)
    {
        ApiEndpoints.Map(app);
        foreach (var routes in app.Services.GetServices<IHttpRouteModule>()) routes.Map(app);
    }
}
