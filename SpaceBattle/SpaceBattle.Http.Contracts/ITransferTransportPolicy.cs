using System.Net;

namespace SpaceBattle.Http;

public interface ITransferTransportPolicy
{
    bool AllowsDestination(Uri origin);
    bool AllowsIncoming(bool https, IPAddress? address);
}
