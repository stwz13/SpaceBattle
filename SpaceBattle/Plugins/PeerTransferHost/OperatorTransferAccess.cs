namespace SpaceBattle.Http;

internal sealed class OperatorTransferAccess(IConfiguration configuration, ITransferTransportPolicy transport) : IOperatorTransferAccess
{
    public OperatorTransferAccess(IConfiguration configuration) : this(configuration, new SecureTransferTransport()) { }

    private readonly IConfiguration _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));

    public IResult? Denial(HttpContext context)
    {
        var token = _configuration["ServerTransfer:OperatorToken"];
        if (string.IsNullOrWhiteSpace(token) || token.Length < 32) return Results.NotFound();

        if (!transport.AllowsIncoming(context.Request.IsHttps, context.Connection.RemoteIpAddress))
            return Results.StatusCode(StatusCodes.Status403Forbidden);

        return OperatorTokenAuthentication.Matches(context, token) ? null : Results.Unauthorized();
    }
}
