namespace Platform.Contracts;

public interface IHandler<in T, TResult>
{
    ValueTask<Outcome<TResult>> Execute(CallContext context, T command);
}
