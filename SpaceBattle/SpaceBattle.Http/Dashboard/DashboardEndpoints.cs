using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace SpaceBattle.Http;

internal sealed partial class DashboardOptions
{
    public bool Enabled { get; set; } = true;
    public string? AccessKey { get; set; }
}

internal static class DashboardEndpoints
{
    public static void Map(WebApplication app, DashboardOptions options)
    {
        var metrics = app.Services.GetRequiredService<DashboardMetrics>();
        metrics.Http.RegisterRoutes(((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints));
        var keyHash = string.IsNullOrEmpty(options.AccessKey)
            ? null : SHA256.HashData(Encoding.UTF8.GetBytes($"dashboard:{options.AccessKey}"));

        app.UseRouting();
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/dashboard"))
            {
                context.Response.Headers.CacheControl = "no-store";
                context.Response.Headers.ContentSecurityPolicy =
                    "default-src 'self'; object-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'none'";
                context.Response.Headers.XContentTypeOptions = "nosniff";
                context.Response.Headers["Referrer-Policy"] = "no-referrer";
                var local = IsLocal(context);
                if (keyHash is null ? !local : !local && !context.Request.IsHttps)
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }
                if (keyHash is not null && !MatchesKey(context.Request.Headers.Authorization, keyHash))
                {
                    context.Response.Headers.WWWAuthenticate = "Basic realm=\"SpaceBattle Dashboard\", charset=\"UTF-8\"";
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return;
                }
                await next(context);
                return;
            }
            if (metrics.Http.FindRoute(context) is { } index)
                await metrics.Http.Track(context, next, index);
            else
                await next(context);
        });

        var dashboard = app.MapGroup("/dashboard");
        dashboard.MapGet("/", (HttpContext context) => context.Request.Path.Value?.EndsWith('/') == true
            ? Asset(app, "index.html", "text/html; charset=utf-8")
            : Results.Redirect($"{context.Request.PathBase}{context.Request.Path}/"));
        dashboard.MapGet("/style.css", () => Asset(app, "style.css", "text/css; charset=utf-8"));
        dashboard.MapGet("/app.js", () => Asset(app, "app.js", "text/javascript; charset=utf-8"));
        dashboard.MapGet("/lab.js", () => Asset(app, "lab.js", "text/javascript; charset=utf-8"));
        dashboard.MapGet("/lab-charts.mjs", () => Asset(app, "lab-charts.mjs", "text/javascript; charset=utf-8"));
        dashboard.MapGet("/plugin-upload.js", () => Asset(app, "plugin-upload.js", "text/javascript; charset=utf-8"));
        DashboardPluginUploadEndpoints.Map(dashboard, options);
        LoadLabEndpoints.Map(dashboard);
        dashboard.MapGet("/api", (int? minutes, string? epoch, long? after, long? until) =>
            Results.Json(metrics.Read(Math.Clamp(minutes ?? 5, 1, 60), epoch, Math.Max(0, after ?? 0), until)));
    }

    private static IResult Asset(WebApplication app, string name, string contentType)
    {
        var file = app.Environment.WebRootFileProvider.GetFileInfo($"dashboard/{name}");
        return file.Exists ? Results.Stream(file.CreateReadStream(), contentType) : Results.NotFound();
    }

    private static bool IsLocal(HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress;
        if (address is null || !IPAddress.IsLoopback(address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address))
            return false;
        var host = context.Request.Host.Host;
        return string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || IPAddress.TryParse(host.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip);
    }

    private static bool MatchesKey(string? authorization, byte[] expectedHash)
    {
        if (authorization is null || !authorization.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
            return false;
        try
        {
            var presentedHash = SHA256.HashData(Convert.FromBase64String(authorization[6..]));
            return CryptographicOperations.FixedTimeEquals(presentedHash, expectedHash);
        }
        catch (FormatException) { return false; }
    }
}
