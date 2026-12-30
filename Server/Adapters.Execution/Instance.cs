using Platform.Contracts;

namespace Adapters.Execution;

public sealed class ExecutionModule : IApplicationModule
{
    public string Id => "execution";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration)
    {
        registration.Provide<IHandler<Func<Reply>, Reply>, Dispatch>(Lifetime.Call);
        RegisterQueries(registration);
    }

    internal static void RegisterQueries(IModuleRegistration registration)
    {
        registration.Provide<IReceiptQuery, GetOperation>(Lifetime.Process, multiple: true);
        registration.Provide<ReceiptQueries, ReceiptQueries>(Lifetime.Process);
    }
    public sealed class Dispatch : IHandler<Func<Reply>, Reply>
    {
        public ValueTask<Outcome<Reply>> Execute(CallContext context, Func<Reply> command)
        {
            var reply = command();
            return ValueTask.FromResult<Outcome<Reply>>(new Outcome<Reply>.Success(reply, reply.Version));
        }
    }
}

public sealed class Instance : IEndpoint, IAsyncDisposable
{
    public IAccess Access { get; }
    private readonly RequestDispatcher _dispatcher;
    private readonly JournalRecovery _recovery;
    private readonly InstanceLifecycle _lifecycle;

    public Instance(ProfileScope root, Address address, string package, Owner owner, IJournalStore store,
        IAccess access, bool durable = true, int capacity = 128, IMeasurements? metrics = null, TimeSpan? timeout = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(store);
        if (durable && !store.Durable) throw new InvalidOperationException("Durable journal required.");
        Access = new AuthorizationProxy(access, root.GetAll<IAuthorizationPolicy>());
        var journal = new JournalAccess(root.Get<IApplication>(), address, package, owner, store, Access,
            root.GetOptional<IStateCodec>() ?? new CanonicalPayload(),
            root.GetOptional<IStoredArgumentCodec>() ?? new CanonicalPayload());
        var queries = root.Get<ReceiptQueries>();
        queries.CheckNames(journal.Application.Operations);
        var observer = new ExecutionObserver(metrics);
        var executor = new OperationExecutor(journal, timeout ?? TimeSpan.FromSeconds(30),
            new OperationCatalog(journal.Application, root.GetAll<OperationVersion>()), root.GetAll<IErrorMapper<Failure>>(),
            root.GetOptional<IOperationDeadline>() ?? new ExecutionDeadline(),
            new FailurePolicies(root.GetAll<IFailurePolicy>()));
        _recovery = new JournalRecovery(journal, executor, observer);
        _lifecycle = new InstanceLifecycle(journal, _recovery, observer);
        _dispatcher = new RequestDispatcher(root, journal, executor, _recovery, observer, capacity,
            root.GetOptional<IArgumentDecoder>() ?? new JsonArgumentDecoder(), queries);
    }

    public Task<Reply> Invoke(string subject, Request request, CancellationToken cancellation = default) =>
        _dispatcher.Invoke(subject, request, cancellation);
    public void Recover() => _recovery.Recover();
    public Journal Export(string subject) => _lifecycle.Export(subject);
    public void ValidateSnapshot(string subject, Journal snapshot) => _lifecycle.ValidateSnapshot(subject, snapshot);
    public void Restore(string subject, Journal snapshot) => _lifecycle.Restore(subject, snapshot);
    public Move Prepare(string subject, Guid id, string target) => _lifecycle.Prepare(subject, id, target);
    public void Cancel(string subject, Guid id) => _lifecycle.Cancel(subject, id);
    public void ResumeTransfer(string subject, Guid id) => _lifecycle.ResumeTransfer(subject, id);
    public void TakeOver(string subject, Move move) => _lifecycle.TakeOver(subject, move);
    public void Deliver(IEventSink sink) => _lifecycle.Deliver(sink);
    public void Resume(string subject, Guid failed) => _lifecycle.Resume(subject, failed);
    internal bool CanEvict() => _lifecycle.CanEvict();
    public ValueTask DisposeAsync() => _dispatcher.DisposeAsync();
}
