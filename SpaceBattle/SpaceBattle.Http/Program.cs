namespace SpaceBattle.Http;

public partial class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        HttpHostModules.Configure(builder.Services, builder.Configuration);
        HostComposition.Configure(builder.Services, builder.Configuration);
        var app = builder.Build();
        ApiEndpoints.Map(app);
        PlayerTokenEndpoints.Map(app);
        PeerTransferEndpoints.Map(app);
        GameRuleEndpoints.Map(app);
        GameProjectionEndpoints.Map(app);
        PlayerProgramEndpoints.Map(app);
        foreach (var routes in app.Services.GetServices<IHttpRouteModule>()) routes.Map(app);
        app.Run();
    }
}
