using Platform.Contracts;

namespace Adapters.Execution;

internal sealed class JournalAccess
{
    private readonly IAccess _access;

    public JournalAccess(IApplication application, Address address, string package, Owner owner, IJournalStore store, IAccess access,
        IStateCodec states, IStoredArgumentCodec arguments)
    {
        ArgumentNullException.ThrowIfNull(application);
        ArgumentNullException.ThrowIfNull(address);
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(access);
        ArgumentException.ThrowIfNullOrWhiteSpace(address.Tenant);
        ArgumentException.ThrowIfNullOrWhiteSpace(owner.Node);
        ArgumentException.ThrowIfNullOrWhiteSpace(package);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(owner.Generation);
        Application = application;
        States = new ValidatedState(application, states);
        Arguments = arguments;
        Address = address;
        Package = package;
        Owner = owner;
        Store = store;
        _access = access;
    }

    public IApplication Application { get; }
    public IStoredArgumentCodec Arguments { get; }
    public ValidatedState States { get; }
    public Address Address { get; }
    public string Package { get; }
    public Owner Owner { get; }
    public IJournalStore Store { get; }

    public Journal New() => new() { Address = Address, Package = Package, Owner = Owner, State = States.Encode(Application.Create()) };
    public void Check(Journal journal)
    {
        if (journal.Address != Address || journal.Package != Package || journal.Owner != Owner)
            throw new Rejection(Failure.Conflict);
    }
    public void Demand(string subject, Permission permission)
    {
        if (string.IsNullOrWhiteSpace(subject) || !_access.Allows(subject, permission)) throw new Rejection(Failure.Forbidden);
    }
    public Journal Current(Journal? existing)
    {
        if (existing == null && Owner.Generation != 1) throw new Rejection(Failure.Conflict);
        var journal = existing ?? New();
        Check(journal);
        return journal;
    }
}
