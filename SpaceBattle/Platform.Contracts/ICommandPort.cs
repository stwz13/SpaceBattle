namespace Platform.Contracts;

public interface ICommandPort<in T>
{
    ValueTask<Receipt> Submit(CallContext context, T command);
}
