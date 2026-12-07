using Microsoft.AspNetCore.Mvc;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class RuleLibraryEndpoints : IHttpRouteModule
{
    public void Map(WebApplication app)
    {
        var routes = app.MapGroup("/rule-library");
        routes.MapGet("", (IGamePluginCatalog catalog) => Results.Ok(new { plugins = catalog.Names }));
        routes.MapGet("/plugins/{package}", (string package, HttpContext context, IGamePluginCatalog catalog) =>
            GameRequestDispatch.Run(context, () =>
            {
                var plugin = catalog.Load(package);
                return Task.FromResult<IResult>(Results.Ok(new
                {
                    plugin.Name,
                    plugin.RequiresGameStart,
                    plugin.Dependencies,
                    actions = plugin.Actions,
                    itemKinds = plugin.ItemKinds.Select(kind => new { kind.Name, kind.ServerManaged }),
                    rules = plugin.Rules.Select(rule => rule.Description()),
                }));
            }));
        routes.MapPost("/describe", Describe);
        routes.MapPut("/plugins/{package}", Publish);
    }

    private static Task<IResult> Describe(HttpContext context, GameRuleLibrary library, IGameInputFacade input) =>
        GameRequestDispatch.Run(context, async () =>
        {
            using var body = new StreamReader(context.Request.Body);
            try
            {
                var normalized = input.ReadRules(await body.ReadToEndAsync(context.RequestAborted), GameInputHttp.Format(context.Request.ContentType));
                var rules = GameInputCompatibility.ToRules(normalized);
                return Results.Ok(new { rules = library.Describe(rules) });
            }
            catch (ArgumentException error) { return Results.BadRequest(new { error = error.Message }); }
            catch (InvalidOperationException error) { return Results.Conflict(new { error = error.Message }); }
        });

    private static async Task<IResult> Publish(string package, HttpContext context,
        [FromServices] GamePluginLoader loader, [FromServices] IConfiguration configuration)
    {
        if (PluginOperatorAccess.Denial(context, configuration) is { } denial) return denial;
        if (context.Request.ContentLength > PublishedPluginFiles.MaximumSize)
            return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
        try
        {
            await loader.Publish(package, context.Request.Body, context.RequestAborted);
            return Results.Created($"/rule-library/plugins/{Uri.EscapeDataString(package)}", new { name = package });
        }
        catch (ArgumentException error) { return Results.BadRequest(error.Message); }
        catch (FormatException error) { return Results.BadRequest(error.Message); }
        catch (InvalidOperationException error) { return Results.Conflict(error.Message); }
    }
}
