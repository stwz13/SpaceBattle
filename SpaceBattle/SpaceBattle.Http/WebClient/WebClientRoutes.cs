namespace SpaceBattle.Http;

internal sealed class WebClientRoutes : IHttpRouteModule
{
    public void Map(WebApplication app)
    {
        var client = app.MapGroup("/play");
        client.MapGet("/", (HttpContext context) => context.Request.Path.Value?.EndsWith('/') == true
            ? Serve(context, app.Environment, "index.html", "text/html; charset=utf-8")
            : Results.Redirect($"{context.Request.PathBase}{context.Request.Path}/"));
        client.MapGet("/{asset}", (string asset, HttpContext context) =>
        {
            var contentType = Path.GetExtension(asset) switch
            {
                ".mjs" => "text/javascript; charset=utf-8",
                ".css" => "text/css; charset=utf-8",
                ".json" when asset == "radar-icons.json" => "application/json; charset=utf-8",
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => null
            };
            if (contentType is null || asset.Any(value => !char.IsAsciiLetterOrDigit(value) && value is not ('.' or '-')))
                return Results.NotFound();
            return Serve(context, app.Environment, asset, contentType);
        });
    }

    private static IResult Serve(HttpContext context, IWebHostEnvironment environment, string file, string contentType)
    {
        var asset = environment.WebRootFileProvider.GetFileInfo($"play/{file}");
        if (!asset.Exists) return Results.NotFound();
        context.Response.Headers.CacheControl = "no-cache";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers.ContentSecurityPolicy =
            "default-src 'self'; base-uri 'none'; frame-ancestors 'none'; object-src 'none'; form-action 'self'";
        return Results.Stream(asset.CreateReadStream(), contentType);
    }
}
