using Platform.Contracts;
using Microsoft.AspNetCore.Http;
using Adapters.Execution;

namespace Adapters.Http;

public sealed class HttpBridge(IEndpoint endpoint)
{
    public async Task Handle(HttpContext context)
    {
        var user = context.User.Identity;
        Reply reply;
        if (user?.IsAuthenticated != true || string.IsNullOrWhiteSpace(user.Name))
            reply = new(Guid.NewGuid(), 0, Error: Failure.Forbidden);
        else
        {
            try
            {
                using var buffer = new MemoryStream();
                var chunk = new byte[8192];
                int count;
                while ((count = await context.Request.Body.ReadAsync(chunk, context.RequestAborted)) > 0)
                {
                    if (buffer.Length + count > 131072) throw new InvalidDataException();
                    buffer.Write(chunk, 0, count);
                }
                var request = Wire.Read<Request>(new System.Text.UTF8Encoding(false, true).GetString(buffer.ToArray()));
                reply = await endpoint.Invoke(user.Name, request, context.RequestAborted);
            }
            catch (Exception error) when (error is InvalidDataException or System.Text.Json.JsonException or ArgumentException)
            { reply = new(Guid.NewGuid(), 0, Error: Failure.InvalidInput); }
            catch (Exception) { reply = new(Guid.NewGuid(), 0, Error: Failure.Internal); }
        }
        context.Response.StatusCode = reply.Error switch
        {
            null => reply.Pending ? 202 : 200,
            Failure.Forbidden => 403,
            Failure.Conflict => 409,
            Failure.Overloaded => 429,
            Failure.Internal => 500,
            _ => 400
        };
        context.Response.Headers["X-Correlation-ID"] = reply.Id.ToString();
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(Wire.Write(reply));
    }
}
