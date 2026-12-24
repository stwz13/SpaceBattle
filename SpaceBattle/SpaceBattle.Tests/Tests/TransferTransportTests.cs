using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Moq;
using SpaceBattle.Http;

namespace SpaceBattle.Tests;

public sealed class TransferTransportTests
{
    [Fact]
    public void Default_policy_accepts_tls_or_local_transport_only()
    {
        ITransferTransportPolicy policy = new SecureTransferTransport();
        Assert.True(policy.AllowsIncoming(true, null));
        Assert.False(policy.AllowsIncoming(false, null));
        Assert.True(policy.AllowsIncoming(false, IPAddress.Loopback.MapToIPv6()));
        Assert.True(policy.AllowsIncoming(false, IPAddress.IPv6Loopback));
        Assert.False(policy.AllowsIncoming(false, IPAddress.Parse("192.0.2.1")));
        Assert.False(PeerTransferOptions.IsPeerAddress("http://192.0.2.1", policy));
        Assert.True(PeerTransferOptions.IsPeerAddress("https://backup.example", policy));
        Assert.True(PeerTransferOptions.IsPeerAddress("http://localhost", policy));
        Assert.False(PeerTransferOptions.IsPeerAddress("ftp://localhost", policy));
    }

    [Fact]
    public void A_custom_policy_does_not_replace_authentication_or_origin_checks()
    {
        var policy = new Mock<ITransferTransportPolicy>();
        var context = new DefaultHttpContext();
        context.Request.Scheme = "https";
        var config = new ConfigurationManager { ["ServerTransfer:OperatorToken"] = new string('a', 40) };
        var access = new OperatorTransferAccess(config, policy.Object);
        Assert.Equal(403, ((IStatusCodeHttpResult)access.Denial(context)!).StatusCode);
        Assert.False(PeerTransferOptions.IsPeerAddress("https://backup.example", policy.Object));
        policy.Setup(p => p.AllowsIncoming(true, null)).Returns(true);
        Assert.Equal(401, ((IStatusCodeHttpResult)access.Denial(context)!).StatusCode);
        policy.Setup(p => p.AllowsDestination(It.IsAny<Uri>())).Returns(true);
        foreach (var address in new[] { "bad", "https://x@y", "https://y/path", "https://y?q", "https://y#fragment" })
            Assert.False(PeerTransferOptions.IsPeerAddress(address, policy.Object));
    }
}
