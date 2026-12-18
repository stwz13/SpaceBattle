using Platform.Contracts;

namespace EchoModule;

public sealed class Echo : IHandler<string, string>
{
    public ValueTask<Outcome<string>> Execute(CallContext context, string command) =>
        ValueTask.FromResult<Outcome<string>>(context.Cancellation.IsCancellationRequested
            ? new Outcome<string>.Rejected(Failure.Canceled)
            : new Outcome<string>.Success(command, 0));
}
