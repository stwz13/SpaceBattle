namespace SpaceBattle.Http;

internal sealed class ServerStopEndpoints(
    ServerStopAccess access, ServerStopLifecycle shutdown, IHostApplicationLifetime lifetime, SpaceBattle.Lib.BattleShutdown signal) : IHttpRouteModule
{
    private readonly ServerStopAccess _access = access ?? throw new ArgumentNullException(nameof(access));
    private readonly ServerStopLifecycle _shutdown = shutdown ?? throw new ArgumentNullException(nameof(shutdown));
    private readonly IHostApplicationLifetime _lifetime = lifetime ?? throw new ArgumentNullException(nameof(lifetime));

    public void Map(WebApplication app)
    {
        var routes = app.MapGroup("/operations/server/stop");
        routes.MapPost("/soft", (HttpContext context) => Stop(context, ServerStopMode.Soft));
        routes.MapPost("/hard", (HttpContext context) => Stop(context, ServerStopMode.Hard));
    }

    private IResult Stop(HttpContext context, ServerStopMode mode)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (_access.Denial(context) is { } denial) return denial;
        if (_lifetime.ApplicationStopping.IsCancellationRequested || !_shutdown.TryRequest(mode))
            return Results.Conflict();

        context.Response.OnCompleted(() =>
        {
            signal.Request();
            return Task.CompletedTask;
        });
        return Results.Accepted();
    }
}
