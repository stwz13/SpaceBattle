namespace Platform.Contracts;

public interface IResultPort<T>
{
    ValueTask<Outcome<T>?> Find(CallContext context);
}
