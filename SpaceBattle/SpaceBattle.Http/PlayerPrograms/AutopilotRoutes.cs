using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class AutopilotRoutes : IHttpRouteModule
{
    public void Map(WebApplication app) => app.MapMethods("/games/{id}/program/autopilot",
        [HttpMethods.Get, HttpMethods.Put, HttpMethods.Delete], Control);

    private static async Task<IResult> Control(HttpContext context, string id, IServerApplication server,
        AutopilotSchedule schedule, AutopilotBattles battles, IPlayerProgramStore store, IProgramTurnReader turns)
    {
        var player = await PlayerRequestAuthentication.Authenticate(context, server.Tokens);
        if (player is null) return Results.Unauthorized();
        if (player.GameId != id) return Results.StatusCode(StatusCodes.Status403Forbidden);

        if (HttpMethods.IsGet(context.Request.Method)) return Results.Ok(schedule.Read(player));
        if (HttpMethods.IsDelete(context.Request.Method)) return Results.Ok(schedule.Stop(player));
        if (schedule.Read(player) is { Enabled: true } active) return Results.Ok(active);
        if (!battles.Available) return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        if (store.Find(player.PlayerId) is null) return Results.Conflict(new { error = "Сначала загрузите программу." });

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            var target = await battles.Find(player, timeout.Token);
            if (target is null) return InactiveBattle();
            await turns.ReadTurn(target.Player, timeout.Token);
            if (!target.IsCurrent) return InactiveBattle();
            return schedule.Enable(target) is { } state
                ? Results.Ok(state)
                : Results.Conflict(new { error = "Сейчас выполняется ход или автопилот занят. Повторите попытку." });
        }
        catch (UnauthorizedAccessException) { return Results.StatusCode(StatusCodes.Status403Forbidden); }
        catch (Exception error) when (error is ServerOverloadedException ||
            error is OperationCanceledException && !context.RequestAborted.IsCancellationRequested)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
        catch (Exception error) when (error is KeyNotFoundException or InvalidOperationException)
        {
            return InactiveBattle();
        }
    }

    private static IResult InactiveBattle() => Results.Conflict(new { error = "Автопилот доступен во время активной партии." });
}
