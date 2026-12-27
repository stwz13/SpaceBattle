using Platform.Contracts;
using EchoModule;

namespace Platform.Tests;

public sealed class SdkTests
{
    [Fact]
    public async Task Handler_returns_a_versioned_result_or_cancellation()
    {
        var call = new CallContext("echo", "one", Guid.NewGuid(), "operator");
        Assert.Equal(new Outcome<string>.Success("ok", 0), await new Echo().Execute(call, "ok"));
        Assert.Equal("operator", call.Subject);
        Assert.Equal(("echo", "one", 1, (long?)null), (call.ApplicationId, call.InstanceId, call.CommandVersion, call.ExpectedVersion));
        var canceled = new CallContext("echo", "one", Guid.NewGuid(), "operator", cancellation: new CancellationToken(true));
        Assert.Equal(new Outcome<string>.Rejected(Failure.Canceled), await new Echo().Execute(canceled, "ignored"));
    }

    [Fact]
    public void Invalid_operation_or_version_fails_before_dispatch()
    {
        Assert.Throws<ArgumentException>(() => new CallContext("a", "i", Guid.Empty, "s"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CallContext("a", "i", Guid.NewGuid(), "s", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CallContext("a", "i", Guid.NewGuid(), "s", 1, -1));
    }
}
