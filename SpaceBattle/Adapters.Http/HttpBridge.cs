using Platform.Contracts;
using Microsoft.AspNetCore.Http;
using Adapters.Execution;

namespace Adapters.Http;

public sealed class HttpBridge(IEndpoint endpoint)
{
    private static readonly IReadOnlyDictionary<Failure, int> ErrorStatus = new Dictionary<Failure, int>
    {
        [Failure.Forbidden] = StatusCodes.Status403Forbidden,
        [Failure.Conflict] = StatusCodes.Status409Conflict,
        [Failure.Overloaded] = StatusCodes.Status429TooManyRequests,
        [Failure.Internal] = StatusCodes.Status500InternalServerError
    };

    private static async Task<Request> ReadRequest(HttpContext context)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int count;
        while ((count = await context.Request.Body.ReadAsync(chunk, context.RequestAborted)) > 0)
        {
            if (buffer.Length + count > 131072) throw new InvalidDataException();
            buffer.Write(chunk, 0, count);
        }
        return Wire.Read<Request>(new System.Text.UTF8Encoding(false, true).GetString(buffer.ToArray()));
    }

    private async Task<Reply> Dispatch(HttpContext context)
    {
        var user = context.User.Identity;
        if (user?.IsAuthenticated != true || string.IsNullOrWhiteSpace(user.Name))
            return new(Guid.NewGuid(), 0, Error: Failure.Forbidden);
        try
        {
            var request = await ReadRequest(context);
            return await endpoint.Invoke(user.Name, request, context.RequestAborted);
        }
        catch (Exception error) when (error is InvalidDataException or System.Text.Json.JsonException or ArgumentException)
        { return new(Guid.NewGuid(), 0, Error: Failure.InvalidInput); }
        catch (Exception) { return new(Guid.NewGuid(), 0, Error: Failure.Internal); }
    }

    private static int Status(Reply reply)
    {
        if (reply.Error is Failure failure)
            return ErrorStatus.GetValueOrDefault(failure, StatusCodes.Status400BadRequest);
        return reply.Pending ? StatusCodes.Status202Accepted : StatusCodes.Status200OK;
    }

    public async Task Handle(HttpContext context)
    {
        var reply = await Dispatch(context);
        context.Response.StatusCode = Status(reply);
        context.Response.Headers["X-Correlation-ID"] = reply.Id.ToString();
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsync(Wire.Write(reply));
    }
}
