namespace Platform.Contracts;

public interface INamedOperation : IOperation
{
    string Name { get; }
}

public abstract class NamedOperation<TState, TInput> : INamedOperation
{
    public abstract string Name { get; }
    public Type Input => typeof(TInput);
    public virtual bool Query => false;
    protected abstract bool Allows(TState state, string subject, TInput input);
    protected abstract object Apply(TState state, CallContext context, TInput input, long version);
    bool IOperation.Allows(object state, string subject, object input) => Allows((TState)state, subject, (TInput)input);
    object IOperation.Apply(object state, CallContext context, object input, long version) =>
        Apply((TState)state, context, (TInput)input, version);
}
