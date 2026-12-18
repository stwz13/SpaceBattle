using Platform.Contracts;
using EchoModule;

namespace Platform.Tests;

public sealed class SdkTests : ICommandPort<string>, IResultPort<string>, IView<string>
{
    private Outcome<string>? _result;
    public async ValueTask<Receipt> Submit(CallContext context, string command)
    {
        _result = await new Echo().Execute(context, command);
        return new Receipt(context.OperationId);
    }
    public ValueTask<Outcome<string>?> Find(CallContext context) => ValueTask.FromResult(_result);
    public string Read(CallContext context) => context.Subject;

    [Fact]
    public async Task Facade_separates_acceptance_from_completion_and_reading()
    {
        var call = new CallContext("echo", "one", Guid.NewGuid(), "operator");
        var api = new ApplicationFacade<string, string, string>(this, this, this);
        Assert.Null(await api.Find(call));
        Assert.Equal(new Receipt(call.OperationId), await api.Submit(call, "ok"));
        Assert.Equal(new Outcome<string>.Success("ok", 0), await api.Find(call));
        Assert.Equal("operator", api.Read(call));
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
