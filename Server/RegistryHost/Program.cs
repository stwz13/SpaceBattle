using Adapters.Execution;
using Adapters.Http;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
var token = Environment.GetEnvironmentVariable("REGISTRY_TOKEN");
if (string.IsNullOrWhiteSpace(token) || token.Length < 32) throw new InvalidOperationException("Missing registry credential.");
var expected = Encoding.UTF8.GetBytes("Bearer " + token);
var registry = new RegistryBridge(new FileStore(builder.Configuration["data"] ?? throw new ArgumentException("Missing --data")));
var app = builder.Build();
app.MapPost("/registry", async context =>
{
    if (!context.Request.IsHttps && !(context.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip)))
    {
        context.Response.StatusCode = 403;
        return;
    }
    if (CryptographicOperations.FixedTimeEquals(expected, Encoding.UTF8.GetBytes(context.Request.Headers.Authorization.ToString())))
        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "node")], "node"));
    await registry.Handle(context);
});
app.Run();
