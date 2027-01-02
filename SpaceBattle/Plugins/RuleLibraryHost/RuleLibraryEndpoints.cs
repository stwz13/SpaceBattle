using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class RuleLibraryEndpoints : IHttpRouteModule
{
    private static readonly JsonElement NullDefaults = JsonSerializer.SerializeToElement<object?>(null);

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
                    components = plugin.RuleComponents.Select(component => new
                    {
                        component.Category, component.Name, component.Parameters
                    }),
                    actions = plugin.Actions,
                    itemKinds = plugin.ItemKinds.Select(kind => new { kind.Name, kind.ServerManaged }),
                    rules = plugin.Rules.Select(rule => new
                    {
                        rule.Name,
                        Defaults = rule.Defaults.ValueKind == JsonValueKind.Undefined ? NullDefaults : rule.Defaults,
                    }),
                }));
            }));
        routes.MapPut("/plugins/{package}", Publish);
    }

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
