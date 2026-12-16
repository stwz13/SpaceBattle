using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class LiveRuleEndpoints : IHttpRouteModule
{
    public void Map(WebApplication app)
    {
        var routes = app.MapGroup("/games/{id}/rules/live");
        routes.MapGet("", (HttpContext context, string id, IServerApplication server, LiveRuleChanges changes) =>
            GameRuleEndpoints.Handle(context, id, server, async player => Results.Ok(await changes.Current(id, player))));
        routes.MapPut("", (HttpContext context, string id, IServerApplication server,
            IGameInputFacade input, LiveRuleChanges changes) =>
            GameRuleEndpoints.Handle(context, id, server, async player =>
            {
                using var body = new StreamReader(context.Request.Body);
                var rules = GameInputCompatibility.ToRules(input.ReadRules(await body.ReadToEndAsync(context.RequestAborted),
                    GameInputHttp.Format(context.Request.ContentType)));
                if (rules.AvailableActions is null)
                    return Results.BadRequest("Live rules require an explicit list of available actions.");
                var revision = await changes.Propose(id, player, rules);
                return Results.Ok(new { revision });
            }));
        routes.MapPost("/{revision:guid}/confirm", (HttpContext context, string id, Guid revision,
            IServerApplication server, LiveRuleChanges changes) =>
            GameRuleEndpoints.Handle(context, id, server, async player =>
            {
                await changes.Confirm(id, player, revision);
                return Results.NoContent();
            }));
        routes.MapPost("/{revision:guid}/apply", (HttpContext context, string id, Guid revision,
            IServerApplication server, LiveRuleChanges changes) =>
            GameRuleEndpoints.Handle(context, id, server, async player =>
            {
                await changes.Apply(id, player, revision);
                return Results.NoContent();
            }));
    }
}
