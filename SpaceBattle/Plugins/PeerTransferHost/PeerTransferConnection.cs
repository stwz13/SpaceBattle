using System.Net;
using System.Net.Http.Headers;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class PeerTransferConnection(IHttpClientFactory clients, Uri origin, string sharedKey) : IPeerTransferConnection
{
    public const string ClientName = "PeerTransfer";

    private static readonly IReadOnlyDictionary<HttpStatusCode, Func<Exception>> Failures =
        new Dictionary<HttpStatusCode, Func<Exception>>
        {
            [HttpStatusCode.Unauthorized] = Refused,
            [HttpStatusCode.Forbidden] = Refused,
            [HttpStatusCode.ServiceUnavailable] = static () => new ServerOverloadedException("The transfer peer is busy."),
            [HttpStatusCode.Conflict] = static () => new TransferConflictException(),
            [HttpStatusCode.NotFound] = static () => new KeyNotFoundException("The transfer peer could not find the game.")
        };

    public async Task<HttpStatusCode> Send(HttpMethod method, string route, HttpContent? content = null)
    {
        using var client = clients.CreateClient(ClientName);
        using var request = new HttpRequestMessage(method, new Uri(origin, route)) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", sharedKey);
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
            return response.StatusCode;
        }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException)
        {
            throw new IOException("The transfer peer did not respond.", error);
        }
    }

    public static void Require(HttpStatusCode actual, HttpStatusCode expected)
    {
        if (actual == expected) return;
        throw Failures.GetValueOrDefault(actual)?.Invoke() ?? new IOException($"The transfer peer returned HTTP {(int)actual}.");
    }

    private static UnauthorizedAccessException Refused() => new("The transfer peer refused the request.");
}
