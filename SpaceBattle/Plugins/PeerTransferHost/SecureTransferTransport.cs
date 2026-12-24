using System.Net;

namespace SpaceBattle.Http;

internal sealed class SecureTransferTransport : ITransferTransportPolicy
{
    public bool AllowsDestination(Uri origin) => origin.Scheme == Uri.UriSchemeHttps ||
        origin.Scheme == Uri.UriSchemeHttp && origin.IsLoopback;

    public bool AllowsIncoming(bool https, IPAddress? address) => https ||
        address is not null && IPAddress.IsLoopback(address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address);
}
