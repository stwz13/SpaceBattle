namespace SpaceBattle.Http;

public partial class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot")
        });
        HostComposition.Configure(builder.Services, builder.Configuration);
        var app = builder.Build();
        ApiEndpoints.Map(app);
        PlayerTokenEndpoints.Map(app);
        PeerTransferEndpoints.Map(app);
        GameRuleEndpoints.Map(app);
        BattleResultEndpoints.Map(app);
        PlayerProgramEndpoints.Map(app);
        foreach (var routes in app.Services.GetServices<IHttpRouteModule>()) routes.Map(app);
        var dashboard = app.Services.GetRequiredService<DashboardOptions>();
        if (dashboard.Enabled) DashboardEndpoints.Map(app, dashboard);
        app.Run();
    }
}
