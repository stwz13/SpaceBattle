namespace Platform.Contracts;

public sealed class ApplicationFacade<TCommand, TResult, TView>(
    ICommandPort<TCommand> commands, IResultPort<TResult> results, IView<TView> views)
    : ICommandPort<TCommand>, IResultPort<TResult>, IView<TView>
{
    public ValueTask<Receipt> Submit(CallContext context, TCommand command) => commands.Submit(context, command);
    public ValueTask<Outcome<TResult>?> Find(CallContext context) => results.Find(context);
    public TView Read(CallContext context) => views.Read(context);
}
