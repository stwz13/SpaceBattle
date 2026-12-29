using Platform.Contracts;
using Platform.Runtime;

public sealed class InstanceAccess(IServerSession session, InstanceRegistry registry, string subject, IAccess access)
    : IInstanceAccess, IRecoveryAccess
{
    public IInstanceSnapshot Snapshot(SharedRequest target) =>
        target.Hosted ? Resolve<IInstanceSnapshot>(target, Permission.Export) : registry.Control(target.Target);

    public IInstanceTransfer Transfer(SharedRequest target) =>
        target.Hosted ? Resolve<IInstanceTransfer>(target, Permission.Transfer) : registry.Control(target.Target);

    private T Resolve<T>(SharedRequest target, Permission permission) where T : class
    {
        if (!access.Allows(subject, permission)) throw new UnauthorizedAccessException();
        return session.Capability<T>(target.Target);
    }

    public IInstanceMaintenance Maintenance(SharedRequest target) => target.Hosted
        ? new AuthorizedMaintenance(session.ForInstance(target.Target), subject, access)
        : registry.Control(target.Target);

    public IInstanceRecovery Recovery(SharedRequest target)
    {
        if (!access.Allows(subject, Permission.Manage)) throw new UnauthorizedAccessException();
        if (target.Hosted) return session.Capability<IInstanceRecovery>(target.Target);
        var maintenance = registry.Control(target.Target);
        return maintenance as IInstanceRecovery ?? throw new KeyNotFoundException("No recovery provider.");
    }

    public Task<Reply> Invoke(string target, Request request) => registry.Invoke(target, request);
}
