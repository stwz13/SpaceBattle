using Platform.Contracts;

namespace Adapters.Execution;

public sealed class SharedDispatch(IWorkPool workers, string key) : IHandler<Func<Reply>, Reply>
{
    public async ValueTask<Outcome<Reply>> Execute(CallContext context, Func<Reply> command)
    {
        var reply = await workers.Run(key, command, context.Cancellation).ConfigureAwait(false);
        return new Outcome<Reply>.Success(reply, reply.Version);
    }
}
