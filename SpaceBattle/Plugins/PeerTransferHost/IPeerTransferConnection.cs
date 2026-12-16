using System.Net;

namespace SpaceBattle.Http;

internal interface IPeerTransferConnection
{
    Task<HttpStatusCode> Send(HttpMethod method, string route, HttpContent? content = null);
}
