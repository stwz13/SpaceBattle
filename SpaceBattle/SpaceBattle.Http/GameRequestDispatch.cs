using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class GameRequestDispatch
{
    public static async Task<IResult> Run(HttpContext context, Func<Task<IResult>> action)
    {
        try { return await action(); }
        catch (ServerOverloadedException)
        {
            context.Response.Headers.RetryAfter = "1";
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
        catch (TransferConflictException error) { return Results.Conflict(new { error = error.Message }); }
        catch (MessageFormatException error) { return Results.BadRequest(new { error = error.Message }); }
        catch (FormatException error) { return Results.BadRequest(new { error = error.Message }); }
        catch (JsonException) { return Results.BadRequest(new { error = "Invalid JSON." }); }
        catch (UnauthorizedAccessException) { return Results.StatusCode(StatusCodes.Status403Forbidden); }
        catch (KeyNotFoundException) { return Results.NotFound(); }
        catch (IOException) { return Results.StatusCode(StatusCodes.Status502BadGateway); }
    }
}
