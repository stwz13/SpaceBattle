using System.Text.Json;
using SpaceBattle.Http;

namespace SpaceBattle.Plugins.PlayerMatchmaking;

internal sealed class PlayerAccountRoutes(PlayerAccounts accounts, IAccountSessions sessions, CredentialRateLimit limits)
    : IHttpRouteModule
{
    private const int BodyLimit = 4096;
    private readonly PlayerAccounts _accounts = accounts ?? throw new ArgumentNullException(nameof(accounts));
    private readonly IAccountSessions _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
    private readonly CredentialRateLimit _limits = limits ?? throw new ArgumentNullException(nameof(limits));

    public void Map(WebApplication app)
    {
        var routes = app.MapGroup("/auth");
        PlayerTransport.Secure(routes);
        routes.MapPost("/register", (Delegate)((HttpContext context) => Read(context, Register)));
        routes.MapPost("/login", (Delegate)((HttpContext context) => Read(context, Login)));
    }

    private IResult Register(PlayerCredentials credentials) => _accounts.Register(credentials) is { } playerId
        ? Results.Json(new { playerId }, statusCode: StatusCodes.Status201Created)
        : Results.Conflict();

    private IResult Login(PlayerCredentials credentials) => _accounts.Verify(credentials) is { } playerId
        ? Results.Ok(_sessions.Issue(playerId))
        : Results.Unauthorized();

    private async Task<IResult> Read(HttpContext context, Func<PlayerCredentials, IResult> handle)
    {
        if (!context.Request.HasJsonContentType())
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
        var bytes = new byte[BodyLimit + 1];
        var size = await context.Request.Body.ReadAtLeastAsync(bytes, bytes.Length, false, context.RequestAborted);
        if (size > BodyLimit) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

        AccountRequest? request;
        try { request = JsonSerializer.Deserialize<AccountRequest>(bytes.AsSpan(0, size), JsonSerializerOptions.Web); }
        catch (JsonException) { return Results.BadRequest(); }
        var credentials = request is null ? null : PlayerCredentials.Parse(request.Login, request.Password);
        if (credentials is null)
            return Results.BadRequest(new { error = "Use a 3–32 character login (letters, digits, _ or -) and a 15–128 character password." });

        using var attempt = _limits.AcquireAttempt(context.Connection.RemoteIpAddress);
        using var worker = _limits.AcquireWorker();
        if (!attempt.IsAcquired || !worker.IsAcquired) return Results.StatusCode(StatusCodes.Status429TooManyRequests);
        context.RequestAborted.ThrowIfCancellationRequested();
        return handle(credentials);
    }

    private sealed record AccountRequest(string? Login, string? Password);
}
